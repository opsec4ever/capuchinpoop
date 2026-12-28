using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Random = UnityEngine.Random;
using UnityEngine.Video;

public partial class Game : MonoBehaviour
{
    public VRPlayer player;
    public Pet pet;
    public GameObject model;
    public Material solid, clear, screenMat, eyeMat;
    public GameObject lobbyMap, voteMap, dreamMap, ruinMap;   // prepared by BuildScene, inactive
    public VideoClip clip;
    public AudioClip horrorSong, voiceLine;
    public GameObject[] hellMonsters;          // prepared by BuildScene
    public AnimationClip[] hellClips;
    public Mesh armsOnly;

    const int N = 15; const float Cell = 3f;
    enum Mode { None, LightsOut, BeMonster, EternalHell }
    class Button { public Transform at; public Action press; public Vector3 half; }
    VideoPlayer video;
    Transform idleScreen;

    readonly List<Button> buttons = new List<Button>();
    readonly List<Transform> drops = new List<Transform>(), orbs = new List<Transform>();
    readonly List<Monster> monsters = new List<Monster>();
    readonly List<Transform> survivors = new List<Transform>();
    readonly bool[,] blocked = new bool[N, N];
    readonly Color[] colors = { Color.white, Color.red, new Color(0.2f, 0.5f, 1f), Color.green, Color.yellow, new Color(0.6f, 0.3f, 0.9f), new Color(1f, 0.5f, 0.7f), new Color(0.25f, 0.25f, 0.25f) };
    Transform world;
    MonkeyAvatar me, twin;
    TextMesh hud, nameText;
    Mode mode;
    string map, playerName;
    float clock, voice, beat, exitHold, pressLock;
    bool caught;
    AudioClip mic;
    readonly float[] samples = new float[256];
    AudioSource rain, ambience, heart, scream;
    Light sun, torch;

    void Start()
    {
        Make.Solid = solid; Make.Clear = clear;
        QualitySettings.pixelLightCount = 4;
        sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(55, -30, 0);
        torch = new GameObject("Torch").AddComponent<Light>();
        torch.transform.SetParent(player.head, false);
        torch.type = LightType.Spot; torch.spotAngle = 55; torch.range = 18; torch.intensity = 2.5f;
        rain = Make.Play(new GameObject("Rain"), "rain", 4f, true, 0.6f);
        ambience = Make.Play(new GameObject("Ambience"), "ambience", 8f, true, 0.7f);
        heart = player.head.gameObject.AddComponent<AudioSource>();
        heart.clip = Make.Sound("beat", 0.6f);
        scream = player.head.gameObject.AddComponent<AudioSource>();
        scream.clip = Make.Sound("scream", 1.6f);
        hud = Make.Text(player.head, new Vector3(0, -0.25f, 1.2f), "", 0.008f);
        me = new MonkeyAvatar(model, true, armsOnly);
        var rt = new RenderTexture(512, 512, 0);
        screenMat.mainTexture = rt;
        var speaker = new GameObject("VideoSpeaker");
        speaker.transform.position = new Vector3(0, 2, 6.6f);
        var audio = speaker.AddComponent<AudioSource>();
        audio.spatialBlend = 1f; audio.minDistance = 2f; audio.maxDistance = 20f;
        video = speaker.AddComponent<VideoPlayer>();
        video.clip = clip; video.isLooping = true; video.targetTexture = rt;
        video.audioOutputMode = VideoAudioOutputMode.AudioSource;
        video.SetTargetAudioSource(0, audio);
        playerName = PlayerPrefs.GetString("name", "Player");
#if UNITY_ANDROID && !UNITY_EDITOR
        UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
        Lobby();
        Connect();
    }

    // ---------- rooms ----------
    void Clear(Color sky, float light, float fog, Vector3 spawn)
    {
        if (world) Destroy(world.gameObject);
        world = new GameObject("World").transform;
        buttons.Clear(); drops.Clear(); orbs.Clear(); monsters.Clear(); survivors.Clear();
        Array.Clear(blocked, 0, blocked.Length);
        twin = null; idleScreen = null; StopHell(); ResetStory(); if (faceEye) Destroy(faceEye.gameObject); video.Stop(); scareTime = 0; mode = Mode.None; caught = false; hud.text = ""; clock = 0; pressLock = 1f;
        RenderSettings.ambientLight = Color.white * light;
        RenderSettings.fogColor = sky; RenderSettings.fogDensity = fog;
        Camera.main.clearFlags = CameraClearFlags.SolidColor;
        Camera.main.backgroundColor = sky;
        sun.intensity = light; torch.enabled = false; rain.volume = 0; ambience.volume = 0.7f; ambience.pitch = 1f;
        Shader.SetGlobalVector("_MapTint", Vector4.one);
        Shader.SetGlobalVector("_Grade", new Vector4(1, 0, 0, 0));
        Shader.SetGlobalVector("_TorchDir", Vector4.zero);
        torch.intensity = 2.5f;
        Physics.SyncTransforms();
        player.Teleport(spawn);
        pet.gameObject.SetActive(true);
        pet.Come();
    }

    void Press(Vector3 pos, float yaw, string label, Action action, Color color)
    {
        var root = new GameObject(label).transform;
        root.SetParent(world);
        root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        float w = Mathf.Max(0.18f, label.Length * 0.04f + 0.06f);
        Make.Box(root, Vector3.zero, new Vector3(w, 0.18f, 0.08f), Make.Mat(color), false);
        Make.Text(root, new Vector3(0, 0, -0.045f), label, 0.009f);
        buttons.Add(new Button { at = root, press = action });
    }

    GameObject Load(GameObject template)
    {
        var g = Instantiate(template, world);
        g.SetActive(true);
        return g;
    }

    void Wall(Vector3 center, Vector3 size)
    {
        var c = new GameObject("Wall").AddComponent<BoxCollider>();
        c.transform.SetParent(world);
        c.transform.position = center;
        c.size = size;
    }

    void Lobby()
    {
        Clear(new Color(0.09f, 0.14f, 0.3f), 1f, 0f, new Vector3(0, 0.05f, -4));
        rain.volume = 0.35f;
        Load(lobbyMap);
        Wall(new Vector3(0, -0.5f, 0), new Vector3(14, 1, 14)); Wall(new Vector3(10, -0.5f, 0), new Vector3(6, 1, 9));
        Wall(new Vector3(-7.2f, 2.1f, 0), new Vector3(0.4f, 4.2f, 14));
        foreach (float z in new[] { -4.35f, 4.35f }) Wall(new Vector3(7.1f, 2.1f, z), new Vector3(0.2f, 4.2f, 5.3f));
        foreach (float z in new[] { -7.2f, 7.2f }) Wall(new Vector3(0, 2.1f, z), new Vector3(14, 4.2f, 0.4f));
        foreach (float z in new[] { -4.7f, 4.7f }) Wall(new Vector3(10, 2.1f, z), new Vector3(6, 4.2f, 0.4f));
        Wall(new Vector3(13.2f, 2.1f, 0), new Vector3(0.4f, 4.2f, 9));
        Wall(new Vector3(3, 4.6f, 0), new Vector3(20, 0.3f, 14));
        Wall(new Vector3(0, 0.53f, 6.4f), new Vector3(3.8f, 1.07f, 1));
        Wall(new Vector3(4.9f, 1.2f, -5), new Vector3(1.6f, 2.4f, 1.6f));
        foreach (float z in new[] { -3.6f, -1.8f, 1.8f, 3.6f }) Wall(new Vector3(-6, 0.33f, z), new Vector3(1.1f, 0.66f, 1.1f));

        // video in both window frames and on the computer when nobody is near
        foreach (float x in new[] { -4.4f, 4.4f })
            Make.Shape(PrimitiveType.Quad, world, new Vector3(x, 2.15f, -7.1f), new Vector3(2.5f, 2.5f, 1), screenMat).transform.rotation = Quaternion.Euler(0, 180, 0);
        idleScreen = new GameObject("IdleScreen").transform;
        idleScreen.SetParent(world);
        Make.Box(idleScreen, new Vector3(0, 2.15f, 6.69f), new Vector3(2.95f, 1.68f, 0.005f), Make.Mat(Color.black, null, 1, true), false);
        Make.Shape(PrimitiveType.Quad, idleScreen, new Vector3(0, 2.15f, 6.68f), new Vector3(1.68f, 1.68f, 1), screenMat);
        video.Play();

        // snow and rain above the skylight
        var snow = Make.Mat(Color.white, null, 1, true);
        var water = Make.Mat(new Color(0.65f, 0.8f, 1f, 0.6f), null, 1, true);
        for (int i = 0; i < 220; i++)
        {
            bool flake = i % 2 == 0;
            var at = new Vector3(Random.Range(-3f, 3f), Random.Range(4.7f, 8f), Random.Range(-3f, 3f));
            drops.Add(Make.Shape(flake ? PrimitiveType.Cube : PrimitiveType.Quad, world, at, flake ? Vector3.one * 0.04f : new Vector3(0.01f, 0.3f, 1), flake ? snow : water).transform);
        }

        for (int i = 0; i < colors.Length; i++)
        {
            int id = i;
            Press(new Vector3(-0.84f + i * 0.24f, 1.76f, 5.9f), 0, " ", () => { PlayerPrefs.SetInt("color", id); Dress(); }, colors[i]);
        }
        const string keys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ_<";
        for (int i = 0; i < keys.Length; i++)
        {
            char k = keys[i];
            Press(new Vector3(-0.9f + i % 10 * 0.2f, 1.55f - i / 10 * 0.19f, 5.9f), 0, k.ToString(), () =>
            {
                if (k == '<') { if (playerName.Length > 0) playerName = playerName.Substring(0, playerName.Length - 1); }
                else if (playerName.Length < 15) playerName += k;
                PlayerPrefs.SetString("name", playerName);
                nameText.text = "Name: " + playerName;
                Dress();
            }, new Color(0.15f, 0.16f, 0.2f));
        }
        nameText = Make.Text(world, new Vector3(0, 1.98f, 5.9f), "Name: " + playerName, 0.009f);
        Press(new Vector3(-6, 1.45f, 0), -90, "Next cosmetic", () => { PlayerPrefs.SetInt("hat", (PlayerPrefs.GetInt("hat") + 1) % Cosmetics.Names.Length); Dress(); }, new Color(0.1f, 0.3f, 0.2f));

        twin = new MonkeyAvatar(model, false);
        twin.root.SetParent(world);
        Make.Text(world, new Vector3(-3.5f, 2.3f, 4.5f), "MIRROR BUDDY", 0.012f);

        Press(new Vector3(11.3f, 1.2f, 2.4f), 90, "HORROR", MapVote, new Color(0.5f, 0, 0));
        Press(new Vector3(11.3f, 1.2f, 0), 90, "DING DONG DITCH (WIP)", () => hud.text = "Ding Dong Ditch is coming soon!", new Color(0.05f, 0.35f, 0.15f));
        Press(new Vector3(11.3f, 1.2f, -2.4f), 90, "SANDBOX (WIP)", () => hud.text = "Sandbox is coming soon!", new Color(0.25f, 0.27f, 0.3f));
        Dress();
    }

    void Dress()
    {
        var c = colors[PlayerPrefs.GetInt("color")];
        int hat = PlayerPrefs.GetInt("hat");
        me.SetColor(c); me.Wear(hat);
        if (twin != null) { twin.SetColor(c); twin.Wear(hat); twin.SetName(playerName); }
    }

    // ---------- voting, on the three panels of the vote map ----------
    void Board(string title, params (string, Action)[] options)
    {
        Clear(Color.black, 1f, 0f, new Vector3(140, 0.05f, 75));
        Load(voteMap);
        var dark = Make.Mat(new Color(0.05f, 0.05f, 0.07f), null, 1, true);
        Make.Box(world, new Vector3(140, 3.95f, 79.15f), new Vector3(6.4f, 1.5f, 0.02f), dark, false);
        Make.Text(world, new Vector3(140, 3.95f, 79.13f), title, 0.028f);
        for (int i = 0; i < options.Length; i++)
        {
            var at = new Vector3(options.Length == 2 ? 138.45f + i * 3.1f : 136.9f + i * 3.1f, 1.87f, 79.15f);
            Make.Box(world, at, new Vector3(2.4f, 1.95f, 0.02f), dark, false);
            var label = Make.Text(world, at + Vector3.back * 0.02f, options[i].Item1, 0.02f);
            buttons.Add(new Button { at = label.transform, press = options[i].Item2, half = new Vector3(1.2f, 0.98f, 0.25f) });
        }
    }

    void MapVote() => Board("VOTE FOR THE MAP", ("BACKROOMS", () => CastVote(0, 0)), ("DREAMCORE", () => CastVote(0, 1)), ("BIG CITY", () => CastVote(0, 2)));

    void ModeVote(string chosen)
    {
        map = chosen;
        Board(map + " wins!\nVote for the mode", ("LIGHTS\nOUT", () => CastVote(1, (int)Mode.LightsOut)), ("BE THE\nMONSTER", () => CastVote(1, (int)Mode.BeMonster)),
            ("ETERNAL\nHELL", () => Board("ARE YOU SURE?\nExtremely scary: screams and jumpscares", ("YES", () => CastVote(1, (int)Mode.EternalHell)), ("NO", () => ModeVote(map)))));
    }

    // ---------- maps ----------
    static Vector3 At(int x, int z) => new Vector3((x - N / 2) * Cell, 0, (z - N / 2) * Cell);
    static Vector2Int CellOf(Vector3 p) => new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(p.x / Cell) + N / 2, 0, N - 1), Mathf.Clamp(Mathf.RoundToInt(p.z / Cell) + N / 2, 0, N - 1));

    void Begin(Mode chosen)
    {
        bool hell = chosen == Mode.EternalHell, dark = chosen == Mode.LightsOut;
        bool dream = map == "Dreamcore" && !hell;   // Eternal Hell always uses the ruined grassland
        var sky = map == "Backrooms" ? new Color(0.45f, 0.4f, 0.18f) : map == "Dreamcore" ? new Color(0.65f, 0.6f, 0.95f) : new Color(0.12f, 0.14f, 0.25f);
        if (dark) sky = Color.black;
        if (hell) sky = new Color(0.2f, 0.01f, 0.02f);
        Clear(sky, dark ? 0.04f : hell ? 0.25f : 0.8f, dark ? 0.06f : hell ? 0.026f : dream ? 0.002f : 0.015f, At(1, 1) + Vector3.up * 2f);
        mode = chosen; torch.enabled = dark || hell; ambience.pitch = 0.45f;
        if (dark) Shader.SetGlobalVector("_MapTint", new Vector4(0.04f, 0.04f, 0.06f, 1));

        if (dream || hell)
        {
            Load(hell ? ruinMap : dreamMap);
            foreach (int e in new[] { -1, 1 })
            {
                Wall(new Vector3(e * 22.8f, 6, 0), new Vector3(0.4f, 16, 46));
                Wall(new Vector3(0, 6, e * 22.8f), new Vector3(46, 16, 0.4f));
            }
            Physics.SyncTransforms();
            for (int x = 0; x < N; x++)
                for (int z = 0; z < N; z++)
                    blocked[x, z] = x == 0 || z == 0 || x == N - 1 || z == N - 1 || Physics.CheckSphere(Ground(At(x, z)) + Vector3.up * 1.8f, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
        else
        {
        Material wall, floor;
        if (map == "Backrooms")
        {
            wall = Make.Mat(Color.white, Make.Tex("wallpaper", new Color(0.82f, 0.74f, 0.35f), new Color(0.55f, 0.48f, 0.2f)), 2);
            floor = Make.Mat(Color.white, Make.Tex("carpet", new Color(0.55f, 0.47f, 0.25f), new Color(0.35f, 0.3f, 0.16f)), 30);
        }
        else
        {
            wall = Make.Mat(Color.white, Make.Tex("windows", new Color(0.3f, 0.32f, 0.38f), new Color(0.18f, 0.18f, 0.22f)), 2);
            floor = Make.Mat(Color.white, Make.Tex("carpet", new Color(0.2f, 0.2f, 0.22f), new Color(0.08f, 0.08f, 0.09f)), 30);
        }
        Make.Box(world, Vector3.down * 0.5f, new Vector3(N * Cell, 1, N * Cell), floor);
        var rng = new System.Random(map.Length);
        for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                bool edge = x == 0 || z == 0 || x == N - 1 || z == N - 1;
                // odd columns stay open and random gaps link them
                if (!edge && (x % 2 == 1 || z % 2 == 1) && !(x % 2 == 0 && z % 2 == 1 && rng.Next(3) == 0)) continue;
                blocked[x, z] = true;
                float h = edge ? 9 : map == "Backrooms" ? 3.2f : rng.Next(3, map == "Big City" ? 12 : 6);
                float w = Cell;
                Make.Box(world, At(x, z) + Vector3.up * h / 2, new Vector3(w, h, w), wall);
            }
        if (map == "Backrooms")
        {
            Make.Box(world, Vector3.up * 3.3f, new Vector3(N * Cell, 0.1f, N * Cell), Make.Mat(new Color(0.75f, 0.7f, 0.5f)));
            for (int x = 1; x < N; x += 2) for (int z = 1; z < N; z += 2) Make.Box(world, At(x, z) + Vector3.up * 3.22f, new Vector3(1.2f, 0.04f, 0.5f), Make.Mat(dark ? Color.black : Color.white, null, 1, true), false);
        }
        }
        player.Teleport(Ground(At(1, 1)) + Vector3.up * 0.05f);
        if (dream) StartDream();
        if (!hell) Press(Ground(At(1, 1)) + new Vector3(0, 1.1f, -1.2f), 180, "LEAVE", Lobby, new Color(0.2f, 0.2f, 0.2f));

        if (KeyHunt) { StartKeyHunt(); monsters.Add(Spawn(At(N - 2, N - 2))); }
        else if (mode == Mode.LightsOut)
        {
            for (int i = 0; i < 5; i++) orbs.Add(Make.Shape(PrimitiveType.Sphere, world, Ground(RandomSpot()) + Vector3.up, Vector3.one * 0.3f, Make.Mat(Color.cyan, null, 1, true)).transform);
            monsters.Add(Spawn(At(N - 2, N - 2)));
        }
        if (mode == Mode.EternalHell)
        {
            pet.gameObject.SetActive(false);
            monsters.Add(SpawnHell(At(N - 4, N - 4)));
            StartHell();
        }
        if (mode == Mode.BeMonster)
            for (int i = 0; i < 5; i++)
            {
                var s = new MonkeyAvatar(model, false);
                s.root.SetParent(world);
                s.root.position = Ground(RandomSpot());
                s.SetColor(colors[1 + i]); s.SetName("Survivor");
                survivors.Add(s.root);
            }
    }

    static Vector3 Ground(Vector3 p) =>
        Physics.Raycast(new Vector3(p.x, 9f, p.z), Vector3.down, out var hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.point.y < 2.5f
            ? hit.point : new Vector3(p.x, 0f, p.z);

    Monster Spawn(Vector3 at)
    {
        var cell = CellOf(at);
        if (blocked[cell.x, cell.y]) at = RandomSpot();   // never start inside a building
        return Monster.Spawn(world, Ground(at), eyeMat);
    }

    Monster SpawnHell(Vector3 at)
    {
        var cell = CellOf(at);
        if (blocked[cell.x, cell.y]) at = RandomSpot();
        int i = monsters.Count % hellMonsters.Length;
        return Monster.Spawn(world, Ground(at), hellMonsters[i], hellClips[i]);
    }

    Vector3 RandomSpot()
    {
        int x, z;
        do { x = Random.Range(1, N - 1); z = Random.Range(1, N - 1); } while (blocked[x, z] || x + z < 12);
        return At(x, z);
    }

    // Breadth-first search: the next cell to walk to on the way from a to b.
    Vector3 Path(Vector3 from, Vector3 to)
    {
        Vector2Int start = CellOf(from), goal = CellOf(to);
        if (start == goal) return to;
        var came = new Dictionary<Vector2Int, Vector2Int> { { goal, goal } };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(goal);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var n = c + d;
                if (n.x < 0 || n.y < 0 || n.x >= N || n.y >= N || blocked[n.x, n.y] || came.ContainsKey(n)) continue;
                came[n] = c;
                if (n == start) return At(c.x, c.y);
                queue.Enqueue(n);
            }
        }
        return from;
    }

    // ---------- every frame ----------
    void Update()
    {
        if (Input()) return;
        float dt = Time.deltaTime;
        Vector3 head = player.head.position;

        for (int i = 0; i < drops.Count; i++)
        {
            var d = drops[i];
            d.position += Vector3.down * (i % 2 == 0 ? 0.7f : 8f) * dt;
            if (d.position.y < 4.65f) d.position += Vector3.up * 3.3f;
        }

        Listen();
        Vector3 l = player.hands[0].position, r = player.hands[1].position;
        Quaternion lr = player.leftController.rotation, rr = player.rightController.rotation;
        me.Pose(head, player.head.rotation, l, r, voice, lr, rr, Curl(0), Curl(1));
        if (idleScreen) idleScreen.gameObject.SetActive(new Vector2(head.x, head.z - 6.7f).magnitude > 4.6f);
        var look = player.head.forward;
        Shader.SetGlobalVector("_TorchPos", head);
        Shader.SetGlobalVector("_TorchDir", new Vector4(look.x, look.y, look.z, torch.enabled ? 1 : 0));
        if (twin != null)
        {
            var at = new Vector3(-3.5f, head.y - player.transform.position.y, 4.5f);
            Vector3 Flip(Vector3 v) => new Vector3(v.x, v.y, -v.z);
            Quaternion FlipQ(Quaternion q) => new Quaternion(-q.x, -q.y, q.z, q.w);
            twin.Pose(at, Quaternion.LookRotation(Flip(player.head.forward), Flip(player.head.up)), at + Flip(r - head), at + Flip(l - head), voice, FlipQ(rr), FlipQ(lr), Curl(1), Curl(0));
        }
        DreamEffects(head, dt);
        if (mode != Mode.None) Play(head, dt);
        NetUpdate();
    }

    static bool Touches(Button b, Vector3 hand)
    {
        if (b.half == Vector3.zero) return Vector3.Distance(b.at.position, hand) < 0.11f;
        var d = hand - b.at.position;
        return Mathf.Abs(d.x) < b.half.x && Mathf.Abs(d.y) < b.half.y && Mathf.Abs(d.z) < b.half.z;
    }

    // x: index finger (trigger), y: other fingers (grip), z: thumb (touch)
    Vector3 Curl(int hand)
    {
        var d = player.Device(hand);
        d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float trigger);
        d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float grip);
        d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryTouch, out bool a);
        d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisTouch, out bool stick);
        return new Vector3(trigger, grip, a || stick ? 1 : 0);
    }

    bool Input()
    {
        pressLock -= Time.deltaTime;
        if (pressLock <= 0)
            foreach (var b in buttons)
                if (Touches(b, player.hands[0].position) || Touches(b, player.hands[1].position))
                {
                    pressLock = 0.6f;
                    player.Device(1).SendHapticImpulse(0, 0.4f, 0.05f);
                    b.press();
                    return true;
                }
        // hold left Y to return to the lobby
        player.Device(0).TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool y);
        exitHold = y ? exitHold + Time.deltaTime : 0;
        if (exitHold < 1.5f) return false;
        exitHold = 0;
        Lobby();
        return true;
    }

    void Listen()
    {
        if (!mic && Microphone.devices.Length > 0) mic = Microphone.Start(null, true, 1, 16000);
        float level = 0;
        int pos = mic ? Microphone.GetPosition(null) - samples.Length : -1;
        if (pos >= 0)
        {
            mic.GetData(samples, pos);
            foreach (var s in samples) level += s * s;
            level = Mathf.Clamp01((Mathf.Sqrt(level / samples.Length) - 0.01f) * 12f);
        }
        voice = Mathf.Lerp(voice, level, 0.4f);
    }

    void Play(Vector3 head, float dt)
    {
        clock += dt;
        if (mode == Mode.BeMonster)
        {
            for (int i = survivors.Count - 1; i >= 0; i--)
            {
                var s = survivors[i];
                Vector3 away = s.position - head; away.y = 0;
                if (away.magnitude < 1.1f) { Destroy(s.gameObject); survivors.RemoveAt(i); scream.Play(); continue; }
                if (away.magnitude > 12f) continue;
                // head for the neighbouring open cell that is farthest from you
                var c = CellOf(s.position);
                Vector3 best = At(c.x, c.y);
                foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    var n = c + d;
                    if (!blocked[n.x, n.y] && Vector3.Distance(At(n.x, n.y), head) > Vector3.Distance(best, head)) best = At(n.x, n.y);
                }
                s.position = Ground(Vector3.MoveTowards(s.position, best, 1.8f * dt));
            }
            hud.text = "Catch them: " + survivors.Count + " left   " + Mathf.CeilToInt(120 - clock) + "s";
            if (survivors.Count == 0) End("YOU GOT THEM ALL");
            else if (clock > 120) End("THEY SURVIVED");
            return;
        }
        if (caught) { Jumpscare(); if (clock > 2.2f) Lobby(); return; }
        if (mode == Mode.EternalHell) HellEffects(head, dt);

        for (int i = orbs.Count - 1; i >= 0; i--)
            if (Vector3.Distance(orbs[i].position, head) < 1f || Vector3.Distance(orbs[i].position, player.hands[1].position) < 0.4f)
            {
                var at = orbs[i].position;
                Send(Msg.Orb, w => Put(w, at));
                Destroy(orbs[i].gameObject); orbs.RemoveAt(i);
            }
        if (mode == Mode.EternalHell) hud.text = clock < 7f ? "Press A for your flashlight" : "Survived " + (int)clock + "s   Best " + PlayerPrefs.GetInt("best") + "s";
        else if (KeyHunt)
        {
            KeyHuntUpdate(dt);
            if (opened || mode == Mode.None) return;
        }
        else
        {
            hud.text = "Orbs left: " + orbs.Count;
            if (orbs.Count == 0) { End("YOU ESCAPED"); return; }
        }
        float nearest = 99;
        float speed = mode == Mode.EternalHell ? Mathf.Min(1.9f + clock * 0.025f, 3.8f) : 1.6f;
        int index = -1;
        foreach (var m in monsters)
        {
            index++;
            var t = m.transform;
            var next = Path(t.position, Prey(NearestHead(t.position, head)));
            next.y = t.position.y;
            var dir = next - t.position;
            if (Follower)   // the room's host moves the monsters; everyone else copies
            {
                if (index < monsterTargets.Length)
                {
                    var goal = monsterTargets[index];
                    var face = goal - t.position; face.y = 0;
                    if (face.sqrMagnitude > 0.01f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(face), 8 * dt);
                    t.position = Vector3.Lerp(t.position, goal, 10 * dt);
                }
            }
            else if (clock > 4 && dir.sqrMagnitude > 0.01f)
            {
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(dir), 8 * dt);
                t.position = Ground(Vector3.MoveTowards(t.position, next, speed * dt));
            }
            var flat = head - t.position; flat.y = 0;
            nearest = Mathf.Min(nearest, flat.magnitude);
            if (flat.magnitude < 0.9f && head.y - t.position.y < 3f && !Physics.Linecast(t.position + Vector3.up * 1.4f, head))
            {
                // jumpscare
                var f = player.head.forward; f.y = 0; f.Normalize();
                t.position = head + f * 0.55f - Vector3.up * 2.3f;
                t.rotation = Quaternion.LookRotation(-f);
                if (mode == Mode.EternalHell) PlayerPrefs.SetInt("best", Mathf.Max(PlayerPrefs.GetInt("best"), (int)clock));
                caught = true; clock = 0; scream.Play(); hud.text = "";
                for (int h = 0; h < 2; h++) player.Device(h).SendHapticImpulse(0, 1f, 1.5f);
                return;
            }
        }
        beat -= dt;
        if (nearest < 12 && beat <= 0)
        {
            heart.Play();
            beat = Mathf.Lerp(0.55f, 1.4f, nearest / 12);
            for (int h = 0; h < 2; h++) player.Device(h).SendHapticImpulse(0, 1 - nearest / 12, 0.1f);
        }
    }

    void End(string message)
    {
        Lobby();
        hud.text = message;
    }
}
