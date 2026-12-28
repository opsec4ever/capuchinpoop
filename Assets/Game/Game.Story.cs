using UnityEngine;

// Dreamcore: find the key, open the ? door.
public partial class Game
{
    Transform item;          // the key
    bool holding, opened;
    float endTime;
    Vector4[] homes;

    bool KeyHunt => mode == Mode.LightsOut && map == "Dreamcore";

    void ResetStory()
    {
        item = null; holding = opened = false; endTime = 0f; homes = null;
    }

    // Keep the monster's paths out of houses you can walk into.
    void UseHomes(Vector4[] list)
    {
        homes = list;
        for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
                if (HomeAt(At(x, z)) >= 0) blocked[x, z] = true;
    }

    int HomeAt(Vector3 p)
    {
        if (homes == null) return -1;
        for (int i = 0; i < homes.Length; i++)
            if (Mathf.Abs(p.x - homes[i].x) < homes[i].z && Mathf.Abs(p.z - homes[i].y) < homes[i].w) return i;
        return -1;
    }

    // Where the monster walks to: you, or the spot outside the door of the house you are in.
    Vector3 Prey(Vector3 head)
    {
        int h = HomeAt(head);
        if (h < 0) return new Vector3(head.x, 0, head.z);
        var center = new Vector3(homes[h].x, 0, homes[h].y);
        return center - center.normalized * 6f;
    }

    void StartKeyHunt()
    {
        UseHomes(DreamHomes.Homes);
        var gold = Make.Mat(new Color(1f, 0.8f, 0.15f), null, 1, true);
        item = new GameObject("Key").transform;
        item.SetParent(world);
        item.position = DreamHomes.Spots[Random.Range(0, DreamHomes.Spots.Length)];
        Make.Box(item, Vector3.zero, new Vector3(0.025f, 0.025f, 0.18f), gold, false);
        Make.Box(item, new Vector3(0, -0.03f, 0.07f), new Vector3(0.02f, 0.05f, 0.025f), gold, false);
        for (int i = 0; i < 8; i++)
            Make.Box(item, new Vector3(Mathf.Sin(i * 0.785f) * 0.04f, Mathf.Cos(i * 0.785f) * 0.04f, -0.12f), Vector3.one * 0.022f, gold, false);
    }

    void Carry()
    {
        if (!item || opened) return;
        for (int i = 0; i < 2 && !holding; i++)
            if (Vector3.Distance(player.hands[i].position, item.position) < 0.25f)
            {
                holding = true;
                holder = i;
                player.Device(i).SendHapticImpulse(0, 0.6f, 0.15f);
            }
        if (!holding) return;
        var hand = player.hands[holder].position;
        item.position = hand + Vector3.up * 0.14f;
        var away = item.position - player.head.position;
        item.rotation = Quaternion.LookRotation(away);
    }
    int holder;

    void KeyHuntUpdate(float dt)
    {
        Carry();
        var door = DreamHomes.Door + Vector3.up * 1.4f;
        bool atDoor = Vector3.Distance(player.hands[holding ? holder : 1].position, door) < 1.3f;
        if (opened)
        {
            hud.text = "The door is open.\nYOU ESCAPED";
            if ((endTime += dt) > 4f) Lobby();
            return;
        }
        hud.text = holding ? "Open the ? door" : atDoor ? "Locked. You need a key." : "Search the houses for a key";
        if (!holding || !atDoor) return;
        Send(Msg.Escape, w => { });
        OpenDoor();
    }

    void OpenDoor()
    {
        if (opened) return;
        opened = true;
        foreach (var r in world.GetComponentsInChildren<Renderer>())
            if (r.name.StartsWith("qdoor")) r.gameObject.SetActive(false);
        if (item) Destroy(item.gameObject);
        foreach (var m in monsters) m.gameObject.SetActive(false);
    }
}
