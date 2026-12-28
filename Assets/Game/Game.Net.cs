using System;
using System.Collections.Generic;
using System.IO;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;

// One private room on Photon Fusion (shared mode). Everything is sent as small messages: no networked prefabs.
public partial class Game : INetworkRunnerCallbacks
{
    const string RoomName = "MonkeyFriendsRoom";
    enum Msg : byte { Pose = 1, Voice, Vote, Go, Monsters, Orb, Escape }

    class Friend
    {
        public MonkeyAvatar body;
        public AudioSource mouth;
        public readonly Queue<float> audio = new Queue<float>();
        public Vector3 head, left, right, leftCurl, rightCurl;
        public Quaternion headRot = Quaternion.identity, leftRot = Quaternion.identity, rightRot = Quaternion.identity;
        public float talk, seen;
        public int room, color = -1, hat = -1;
        public bool hasKey, placed;
    }

    NetworkRunner runner;
    readonly Dictionary<PlayerRef, Friend> friends = new Dictionary<PlayerRef, Friend>();
    readonly Dictionary<PlayerRef, int> votes = new Dictionary<PlayerRef, int>();
    Vector3[] monsterTargets = new Vector3[0];
    int voteStage = -1, micRead;
    float nextPose, nextVoiceSend, voteDeadline;

    bool Online => runner && runner.IsRunning && friends.Count > 0;
    bool Follower => Online && !runner.IsSharedModeMasterClient;
    // Which place you are in; friends are only shown when this matches.
    int RoomId => mode != Mode.None ? 10 + (map == "Dreamcore" ? 1 : map == "Big City" ? 2 : 0) * 4 + (int)mode : twin != null ? 0 : 1;

    async void Connect()
    {
        if (string.IsNullOrEmpty(PhotonAppSettings.Global.AppSettings.AppIdFusion))
        {
            Debug.LogError("No Fusion App ID. Open the Fusion Hub in Unity, paste it and rebuild.");
            return;
        }
        runner = new GameObject("Runner").AddComponent<NetworkRunner>();
        runner.AddCallbacks(this);
        var result = await runner.StartGame(new StartGameArgs { GameMode = GameMode.Shared, SessionName = RoomName, PlayerCount = 8 });
        if (!result.Ok) Debug.LogError("Could not join the room: " + result.ShutdownReason);
    }

    // ---------- sending ----------
    void Send(Msg type, Action<BinaryWriter> write)
    {
        if (!Online) return;
        var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        w.Write((byte)type);
        write(w);
        var data = stream.ToArray();
        var key = ReliableKey.FromInts((int)type, 0, 0, 0);
        foreach (var p in runner.ActivePlayers)
            if (p != runner.LocalPlayer) runner.SendReliableDataToPlayer(p, key, data);
    }

    static void Put(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    static void Put(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
    static Vector3 GetV(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    static Quaternion GetQ(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    void NetUpdate()
    {
        if (Time.time >= nextPose && Online)
        {
            nextPose = Time.time + 0.1f;
            Send(Msg.Pose, w =>
            {
                w.Write(RoomId);
                Put(w, player.head.position); Put(w, player.head.rotation);
                Put(w, player.hands[0].position); Put(w, player.leftController.rotation); Put(w, Curl(0));
                Put(w, player.hands[1].position); Put(w, player.rightController.rotation); Put(w, Curl(1));
                w.Write(voice); w.Write(PlayerPrefs.GetInt("color")); w.Write(PlayerPrefs.GetInt("hat")); w.Write(playerName);
                w.Write(KeyHunt && holding);
            });
            if (mode != Mode.None && !Follower)
                Send(Msg.Monsters, w =>
                {
                    w.Write(RoomId);
                    w.Write(monsters.Count);
                    foreach (var m in monsters) Put(w, m.transform.position);
                });
        }
        SendVoice();

        foreach (var f in friends.Values)
        {
            bool here = f.placed && f.room == RoomId && Time.time - f.seen < 3f;
            f.body.root.gameObject.SetActive(here);
            f.mouth.transform.position = f.head;
            f.mouth.mute = !here;
            if (!here) continue;
            f.body.Pose(f.head, f.headRot, f.left, f.right, f.talk, f.leftRot, f.rightRot, f.leftCurl, f.rightCurl);
            if (f.hasKey && item && !holding) item.position = f.right + Vector3.up * 0.14f;
        }
        if (voteStage >= 0 && Online && runner.IsSharedModeMasterClient && votes.Count > 0 && (votes.Count > friends.Count || Time.time > voteDeadline))
            Tally();
    }

    // ---------- voice (simple, radio quality) ----------
    void SendVoice()
    {
        if (!mic || Time.time < nextVoiceSend) return;
        nextVoiceSend = Time.time + 0.2f;
        int now = Microphone.GetPosition(null), count = (now - micRead + mic.samples) % mic.samples;
        int from = micRead;
        micRead = now;
        if (count < 2 || count > 8000 || voice < 0.05f || !Online) return;
        var raw = new float[count];
        mic.GetData(raw, from);
        Send(Msg.Voice, w =>
        {
            w.Write(count / 2);
            for (int i = 0; i + 1 < count; i += 2)   // 16 kHz to 8 kHz, one byte per sample
            {
                float s = (raw[i] + raw[i + 1]) * 0.5f;
                float squeezed = Mathf.Sign(s) * Mathf.Log(1f + 255f * Mathf.Min(1f, Mathf.Abs(s))) / Mathf.Log(256f);
                w.Write((byte)Mathf.RoundToInt((squeezed + 1f) * 127.5f));
            }
        });
    }

    Friend AddFriend(PlayerRef p)
    {
        if (friends.TryGetValue(p, out var f)) return f;
        f = new Friend { body = new MonkeyAvatar(model, false) };
        f.mouth = new GameObject("FriendVoice").AddComponent<AudioSource>();
        f.mouth.spatialBlend = 1f; f.mouth.minDistance = 2f; f.mouth.maxDistance = 30f;
        var queue = f.audio;
        f.mouth.clip = AudioClip.Create("voice", 8000, 1, 8000, true, data =>
        {
            lock (queue)
                for (int i = 0; i < data.Length; i++) data[i] = queue.Count > 0 ? queue.Dequeue() : 0f;
        });
        f.mouth.loop = true;
        f.mouth.Play();
        f.body.root.gameObject.SetActive(false);
        friends[p] = f;
        return f;
    }

    void RemoveFriend(PlayerRef p)
    {
        if (!friends.TryGetValue(p, out var f)) return;
        Destroy(f.body.root.gameObject);
        Destroy(f.mouth.gameObject);
        friends.Remove(p);
        votes.Remove(p);
    }

    // ---------- voting ----------
    // stage 0: map, stage 1: mode. Alone, your choice wins at once.
    void CastVote(int stage, int choice)
    {
        if (!Online) { Apply(stage, choice, Environment.TickCount); return; }
        if (voteStage != stage) { voteStage = stage; votes.Clear(); }
        if (votes.Count == 0) voteDeadline = Time.time + 15f;
        votes[runner.LocalPlayer] = choice;
        Send(Msg.Vote, w => { w.Write(stage); w.Write(choice); });
        hud.text = "Vote sent. Waiting for friends...";
    }

    void Tally()
    {
        var count = new int[4];
        foreach (var v in votes.Values) count[v]++;
        int best = 0;
        for (int i = 1; i < count.Length; i++) if (count[i] > count[best]) best = i;
        int stage = voteStage, seed = Environment.TickCount;
        Send(Msg.Go, w => { w.Write(stage); w.Write(best); w.Write(seed); });
        Apply(stage, best, seed);
    }

    void Apply(int stage, int choice, int seed)
    {
        voteStage = -1;
        votes.Clear();
        if (stage == 0) { ModeVote(new[] { "Backrooms", "Dreamcore", "Big City" }[choice]); return; }
        UnityEngine.Random.InitState(seed);   // same key spot and orbs for everyone
        monsterTargets = new Vector3[0];
        Begin((Mode)choice);
    }

    // The monster goes after whoever is closest to it.
    Vector3 NearestHead(Vector3 from, Vector3 mine)
    {
        foreach (var f in friends.Values)
            if (f.placed && f.room == RoomId && (f.head - from).sqrMagnitude < (mine - from).sqrMagnitude) mine = f.head;
        return mine;
    }

    // ---------- receiving ----------
    public void OnReliableDataReceived(NetworkRunner r, PlayerRef from, ReliableKey key, ArraySegment<byte> data)
    {
        var read = new BinaryReader(new MemoryStream(data.Array, data.Offset, data.Count));
        var type = (Msg)read.ReadByte();
        var f = AddFriend(from);
        if (type == Msg.Pose)
        {
            f.room = read.ReadInt32();
            f.head = GetV(read); f.headRot = GetQ(read);
            f.left = GetV(read); f.leftRot = GetQ(read); f.leftCurl = GetV(read);
            f.right = GetV(read); f.rightRot = GetQ(read); f.rightCurl = GetV(read);
            f.talk = read.ReadSingle();
            int color = read.ReadInt32(), hat = read.ReadInt32();
            string name = read.ReadString();
            f.hasKey = read.ReadBoolean();
            if (color != f.color) f.body.SetColor(colors[f.color = color]);
            if (hat != f.hat) f.body.Wear(f.hat = hat);
            f.body.SetName(name);
            f.placed = true;
            f.seen = Time.time;
        }
        else if (type == Msg.Voice)
        {
            int n = read.ReadInt32();
            lock (f.audio)
            {
                if (f.audio.Count > 8000) f.audio.Clear();   // drop old audio instead of lagging behind
                for (int i = 0; i < n; i++)
                {
                    float s = read.ReadByte() / 127.5f - 1f;
                    f.audio.Enqueue(Mathf.Sign(s) * (Mathf.Pow(256f, Mathf.Abs(s)) - 1f) / 255f);
                }
            }
        }
        else if (type == Msg.Vote)
        {
            int stage = read.ReadInt32(), choice = read.ReadInt32();
            if (voteStage != stage) { voteStage = stage; votes.Clear(); }
            if (votes.Count == 0) voteDeadline = Time.time + 15f;
            votes[from] = choice;
        }
        else if (type == Msg.Go)
        {
            int stage = read.ReadInt32(), choice = read.ReadInt32(), seed = read.ReadInt32();
            Apply(stage, choice, seed);
        }
        else if (type == Msg.Monsters)
        {
            if (read.ReadInt32() != RoomId) return;
            monsterTargets = new Vector3[read.ReadInt32()];
            for (int i = 0; i < monsterTargets.Length; i++) monsterTargets[i] = GetV(read);
        }
        else if (type == Msg.Orb)
        {
            var at = GetV(read);
            for (int i = orbs.Count - 1; i >= 0; i--)
                if (Vector3.Distance(orbs[i].position, at) < 0.5f) { Destroy(orbs[i].gameObject); orbs.RemoveAt(i); }
        }
        else if (type == Msg.Escape && KeyHunt) OpenDoor();
    }

    public void OnPlayerJoined(NetworkRunner r, PlayerRef p) { if (p != r.LocalPlayer) AddFriend(p); }
    public void OnPlayerLeft(NetworkRunner r, PlayerRef p) => RemoveFriend(p);
    public void OnShutdown(NetworkRunner r, ShutdownReason reason)
    {
        foreach (var p in new List<PlayerRef>(friends.Keys)) RemoveFriend(p);
    }
    public void OnObjectExitAOI(NetworkRunner r, NetworkObject o, PlayerRef p) { }
    public void OnObjectEnterAOI(NetworkRunner r, NetworkObject o, PlayerRef p) { }
    public void OnInput(NetworkRunner r, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput input) { }
    public void OnConnectedToServer(NetworkRunner r) { }
    public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) { }
    public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnConnectFailed(NetworkRunner r, NetAddress address, NetConnectFailedReason reason) { }
    public void OnUserSimulationMessage(NetworkRunner r, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> sessions) { }
    public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner r, HostMigrationToken token) { }
    public void OnSceneLoadDone(NetworkRunner r) { }
    public void OnSceneLoadStart(NetworkRunner r) { }
    public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey key, float progress) { }
}
