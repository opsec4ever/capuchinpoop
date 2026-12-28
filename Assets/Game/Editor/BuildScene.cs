using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildScene
{
    [MenuItem("Game/Build Test Scene")]
    internal static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Object.DestroyImmediate(Camera.main.gameObject);

        var brown = new Color(0.5f, 0.32f, 0.18f);
        Directory.CreateDirectory("Assets/Game/Materials");
        var solid = Asset("Solid", "Standard");
        var clear = Asset("Clear", "Sprites/Default");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/playermodel.glb");
        if (!model) throw new System.Exception("playermodel.glb was not imported. Check that glTFast is installed.");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

        var root = new GameObject("Player") { layer = 2 };
        var rb = root.AddComponent<Rigidbody>();
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        var player = root.AddComponent<VRPlayer>();
        var cam = new GameObject("Head", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera", layer = 2 };
        cam.transform.SetParent(root.transform, false);
        cam.transform.localPosition = Vector3.up * 1.4f;
        cam.GetComponent<Camera>().nearClipPlane = 0.05f;
        cam.AddComponent<SphereCollider>().radius = 0.15f;
        player.head = cam.transform;
        Transform Child(string name)
        {
            var g = new GameObject(name) { layer = 2 };
            g.transform.SetParent(root.transform, false);
            return g.transform;
        }
        player.body = Child("Body");
        var capsule = player.body.gameObject.AddComponent<CapsuleCollider>();
        capsule.radius = 0.18f;
        capsule.height = 1.3f;
        player.head.gameObject.layer = 2;
        player.leftController = Child("LeftController");
        player.rightController = Child("RightController");
        player.leftController.localPosition = new Vector3(-0.25f, 1f, 0.2f);
        player.rightController.localPosition = new Vector3(0.25f, 1f, 0.2f);
        player.hands = new[] { Child("LeftHand"), Child("RightHand") };

        var fur = new Color(0.2f, 0.65f, 0.65f);
        var pip = new GameObject("Pip") { layer = 2 };
        pip.transform.position = new Vector3(0, 0, 1.3f);
        var body = pip.AddComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var col = pip.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0, 0.35f, 0); col.height = 0.7f; col.radius = 0.18f;
        var pet = pip.AddComponent<Pet>();
        pet.player = player;
        Part(PrimitiveType.Sphere, pip.transform, new Vector3(0, 0.25f, 0), new Vector3(0.3f, 0.38f, 0.26f), fur);
        pet.head = Pivot(pip.transform, new Vector3(0, 0.53f, 0));
        Part(PrimitiveType.Sphere, pet.head, Vector3.zero, Vector3.one * 0.3f, fur);
        pet.eyes = Pivot(pet.head, new Vector3(0, 0.03f, 0.14f));
        foreach (float x in new[] { -0.06f, 0.06f })
        {
            Part(PrimitiveType.Sphere, pet.eyes, new Vector3(x, 0, 0), Vector3.one * 0.05f, Color.black);
            Part(PrimitiveType.Sphere, pet.head, new Vector3(x * 2.5f, 0.13f, 0), Vector3.one * 0.11f, fur);
        }
        pet.leftArm = Pivot(pip.transform, new Vector3(-0.14f, 0.35f, 0));
        pet.rightArm = Pivot(pip.transform, new Vector3(0.14f, 0.35f, 0));
        foreach (var arm in new[] { pet.leftArm, pet.rightArm })
            Part(PrimitiveType.Capsule, arm, new Vector3(0, -0.11f, 0), new Vector3(0.07f, 0.12f, 0.07f), fur);

        var game = new GameObject("Game").AddComponent<Game>();
        game.player = player;
        game.pet = pet;
        game.model = model;
        game.lobbyMap = Template("lobby", "lobby", null);
        game.voteMap = Template("votemap", "votemap", "");
        game.dreamMap = Template("dreamcore", "dreamcore", "solid");
        game.ruinMap = Template("eh", "eh", "solid");
        game.screenMat = Asset("Screen", "Sprites/Default");
        game.eyeMat = Asset("Eye", "Sprites/Default");
        game.eyeMat.mainTexture = Load<Texture2D>("eye.png");
        game.clip = Load<UnityEngine.Video.VideoClip>("clip.mp4");
        game.horrorSong = Load<AudioClip>("P11.mp3");
        game.voiceLine = Load<AudioClip>("voice.wav");
        game.armsOnly = ArmsOnly(model);
        // height, centre and feet offsets were measured from each model's animation
        game.hellMonsters = new[]
        {
            HellMonster("mon_disco", 2.026f, -0.087f, -1.438f, 0.700f),
            HellMonster("mon_pepsi", 1.478f, 0.643f, -0.878f, 0.972f),
            HellMonster("mon_abstracted", 1.864f, -0.064f, -1.326f, 0.638f),
        };
        game.hellClips = new[] { Clip("mon_disco"), Clip("mon_pepsi"), Clip("mon_abstracted") };
        game.solid = solid;
        game.clear = clear;

        EditorSceneManager.SaveScene(scene, "Assets/Game/Main.unity");
    }

    static T Load<T>(string file) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>("Assets/Game/" + file);
        if (!a) throw new System.Exception("Missing or not imported: Assets/Game/" + file);
        return a;
    }

    // A copy of a map in the scene (so its colliders are baked into the build), using the Game/Map shader.
    static GameObject Template(string name, string file, string solidFilter)
    {
        var map = Object.Instantiate(Load<GameObject>(file + ".glb"));
        map.name = name + "Template";
        var shader = Load<Shader>("Map.shader");
        foreach (var r in map.GetComponentsInChildren<MeshRenderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                var m = new Material(shader) { enableInstancing = true };
                if (src.HasProperty("baseColorTexture"))
                {
                    m.mainTexture = src.GetTexture("baseColorTexture");
                    m.mainTextureScale = src.GetTextureScale("baseColorTexture");
                    m.mainTextureOffset = src.GetTextureOffset("baseColorTexture");
                }
                if (src.HasProperty("baseColorFactor")) m.color = src.GetColor("baseColorFactor").gamma;
                mats[i] = m;
            }
            r.sharedMaterials = mats;
            if (solidFilter != null && (r.name.Contains(solidFilter) || (r.transform.parent != null && r.transform.parent.name.Contains(solidFilter))))
                r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
        }
        map.SetActive(false);
        return map;
    }

    // The player model cut down to arms and hands, for your own view.
    static Mesh ArmsOnly(GameObject model)
    {
        var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var mesh = Object.Instantiate(skin.sharedMesh);
        var weights = mesh.boneWeights;
        bool Arm(int v)
        {
            for (var b = skin.bones[weights[v].boneIndex0]; b; b = b.parent)
                if (b.name.StartsWith("upperarm_")) return true;
            return false;
        }
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var all = mesh.GetTriangles(s);
            var keep = new System.Collections.Generic.List<int>();
            for (int i = 0; i < all.Length; i += 3)
                if (Arm(all[i]) && Arm(all[i + 1]) && Arm(all[i + 2])) keep.AddRange(new[] { all[i], all[i + 1], all[i + 2] });
            mesh.SetTriangles(keep, s);
        }
        AssetDatabase.CreateAsset(mesh, "Assets/Game/ArmsOnly.asset");
        return mesh;
    }

    static AnimationClip Clip(string file)
    {
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath("Assets/Game/" + file + ".glb"))
            if (a is AnimationClip clip) return clip;
        Debug.LogWarning(file + ": no animation imported, the monster will not move its body.");
        return null;
    }

    // Sizes a model to 2.8 m, stands it on its own origin and switches it to the map shader.
    static GameObject HellMonster(string file, float height, float centreX, float feetY, float centreZ)
    {
        float scale = 2.8f / height;
        var holder = new GameObject(file + "Template");
        var model = Object.Instantiate(Load<GameObject>(file + ".glb"), holder.transform);
        model.transform.localScale *= scale;
        model.transform.localPosition = new Vector3(centreX * scale, -feetY * scale, -centreZ * scale);
        var shader = Load<Shader>("Map.shader");
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            r.updateWhenOffscreen = true;
            var mesh = Object.Instantiate(r.sharedMesh);
            var white = new Color[mesh.vertexCount];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            mesh.colors = white;
            r.sharedMesh = mesh;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                var m = new Material(shader);
                foreach (var name in new[] { "baseColorTexture", "diffuseTexture" })
                    if (src.HasProperty(name) && src.GetTexture(name))
                    {
                        m.mainTexture = src.GetTexture(name);
                        m.mainTextureScale = src.GetTextureScale(name);
                        m.mainTextureOffset = src.GetTextureOffset(name);
                    }
                var tint = Color.white;
                foreach (var name in new[] { "baseColorFactor", "diffuseFactor" })
                    if (src.HasProperty(name)) tint = src.GetColor(name).gamma;
                m.color = tint * 1.25f;
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
        holder.SetActive(false);
        return holder;
    }

    static Material Asset(string name, string shader)
    {
        string path = "Assets/Game/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find(shader)), path);
        return m;
    }

    static Transform Pivot(Transform parent, Vector3 pos)
    {
        var t = new GameObject("Pivot").transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Color c)
    {
        var g = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        Paint(g, c);
        return g.transform;
    }

    static void Paint(GameObject g, Color c)
    {
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = new Material(r.sharedMaterial) { color = c };
    }
}
