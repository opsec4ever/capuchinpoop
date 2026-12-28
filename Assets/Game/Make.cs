using UnityEngine;

// Procedural textures, shapes and sounds.
public static class Make
{
    public static Material Solid, Clear;

    public static Texture2D Tex(string kind, Color a, Color b)
    {
        const int n = 128;
        var t = new Texture2D(n, n);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float grain = Mathf.PerlinNoise(x * 0.12f, y * 0.12f), fine = Mathf.PerlinNoise(x * 0.7f, y * 0.7f);
                float k = grain * 0.4f;
                if (kind == "brick") k = y % 32 < 3 || (x + (y / 32 % 2) * 32) % 64 < 3 ? 1f : fine * 0.3f;
                if (kind == "wood") k = x % 32 < 2 ? 1f : Mathf.PerlinNoise(x * 0.3f, y * 0.03f) * 0.8f;
                if (kind == "wallpaper") k = (x % 24 < 3 ? 0.6f : 0f) + fine * 0.3f;
                if (kind == "carpet") k = fine * 0.9f;
                if (kind == "checker") k = (x / 64 + y / 64) % 2 == 0 ? fine * 0.15f : 1f;
                var c = Color.Lerp(a, b, k);
                if (kind == "windows" && x % 32 > 7 && x % 32 < 25 && y % 32 > 7 && y % 32 < 26)
                    c = (x / 32 * 7 + y / 32 * 13) % 5 < 2 ? new Color(1f, 0.85f, 0.45f) : new Color(0.08f, 0.1f, 0.18f);
                t.SetPixel(x, y, c);
            }
        t.Apply();
        return t;
    }

    public static Material Mat(Color c, Texture tex = null, float tile = 1f, bool clear = false)
    {
        var m = new Material(clear ? Clear : Solid) { color = c };
        if (tex) { m.mainTexture = tex; m.mainTextureScale = Vector2.one * tile; }
        return m;
    }

    public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Material m, bool solid = false)
    {
        var g = GameObject.CreatePrimitive(type);
        if (!solid) Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    public static GameObject Box(Transform p, Vector3 pos, Vector3 size, Material m, bool solid = true) =>
        Shape(PrimitiveType.Cube, p, pos, size, m, solid);

    public static TextMesh Text(Transform parent, Vector3 pos, string text, float size = 0.02f)
    {
        var g = new GameObject("Text");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        var t = g.AddComponent<TextMesh>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        g.GetComponent<MeshRenderer>().sharedMaterial = t.font.material;
        t.text = text;
        t.fontSize = 64;
        t.characterSize = size;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        return t;
    }

    // Positions are relative to the point between the eyes.
    public static void Cosmetic(Transform p, int id)
    {
        Material red = Mat(new Color(0.8f, 0.05f, 0.08f)), white = Mat(Color.white), gold = Mat(new Color(1f, 0.75f, 0.1f)), black = Mat(new Color(0.05f, 0.05f, 0.05f));
        void Add(PrimitiveType t, float x, float y, float z, float w, float h, float d, Material m) => Shape(t, p, new Vector3(x, y, z), new Vector3(w, h, d), m);
        if (id == 1) { Add(PrimitiveType.Cylinder, 0, 0.11f, -0.03f, 0.24f, 0.025f, 0.24f, white); Add(PrimitiveType.Sphere, 0, 0.16f, -0.04f, 0.2f, 0.18f, 0.2f, red); Add(PrimitiveType.Sphere, 0.1f, 0.22f, -0.07f, 0.07f, 0.07f, 0.07f, white); }
        if (id == 2) { Add(PrimitiveType.Cylinder, 0, 0.14f, -0.04f, 0.2f, 0.03f, 0.2f, gold); for (int i = 0; i < 6; i++) Add(PrimitiveType.Cube, Mathf.Sin(i * 1.047f) * 0.09f, 0.19f, -0.04f + Mathf.Cos(i * 1.047f) * 0.09f, 0.03f, 0.07f, 0.03f, gold); }
        if (id == 3) foreach (float x in new[] { -0.09f, 0.09f }) { Add(PrimitiveType.Capsule, x, 0.15f, -0.03f, 0.05f, 0.07f, 0.05f, red); }
        if (id == 4) { foreach (float x in new[] { -0.056f, 0.056f }) Add(PrimitiveType.Cube, x, 0, 0.075f, 0.09f, 0.055f, 0.01f, black); Add(PrimitiveType.Cube, 0, 0.01f, 0.075f, 0.04f, 0.012f, 0.01f, black); }
        if (id == 5) { Add(PrimitiveType.Cylinder, 0, 0.12f, -0.04f, 0.26f, 0.01f, 0.26f, black); Add(PrimitiveType.Cylinder, 0, 0.21f, -0.04f, 0.17f, 0.085f, 0.17f, black); }
        if (id == 6) for (int i = 0; i < 16; i++) Add(PrimitiveType.Sphere, Mathf.Sin(i * 0.393f) * 0.12f, 0.24f, -0.04f + Mathf.Cos(i * 0.393f) * 0.12f, 0.045f, 0.025f, 0.045f, gold);
    }

    // kind: rain, ambience, growl, scream, beat
    public static AudioClip Sound(string kind, float seconds)
    {
        const int rate = 22050;
        var data = new float[(int)(rate * seconds)];
        var rng = new System.Random(7);
        float low = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / rate, noise = (float)rng.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.08f;
            float s = 0f;
            if (kind == "rain") s = low * 0.5f + noise * 0.04f;
            if (kind == "ambience") s = (Mathf.Sin(t * 6.283f * 110f) + Mathf.Sin(t * 6.283f * 165f) + Mathf.Sin(t * 6.283f * 220f)) * 0.04f * (0.6f + 0.4f * Mathf.Sin(t * 6.283f / seconds));
            if (kind == "growl") s = Mathf.Sin(t * 6.283f * 48f + low * 8f) * (0.4f + 0.3f * Mathf.Sin(t * 37f)) + low;
            if (kind == "scream") s = Mathf.Clamp((Mathf.Sin(t * 6.283f * (700f + 300f * Mathf.Sin(t * 45f))) + noise) * 2f, -1f, 1f) * 0.8f;
            if (kind == "beat") s = Mathf.Sin(t * 6.283f * 55f) * (Mathf.Exp(-t * 18f) + (t > 0.25f ? Mathf.Exp(-(t - 0.25f) * 18f) : 0f));
            if (kind == "crackle") s = low * 0.25f + (rng.NextDouble() < 0.0015 ? noise : 0f);
            if (kind == "musicbox")   // a slow, slightly out of tune lullaby
            {
                float[] notes = { 523f, 659f, 587f, 440f, 494f, 392f, 415f, 330f };
                int n = (int)(t / 1.5f) % 8;
                float since = t % 1.5f, pitch = notes[n] * (n % 3 == 2 ? 0.975f : 1f);
                s = (Mathf.Sin(t * 6.283f * pitch) + 0.3f * Mathf.Sin(t * 6.283f * pitch * 2.01f)) * Mathf.Exp(-since * 2.5f) * 0.25f + Mathf.Sin(t * 6.283f * 55f) * 0.05f;
            }
            if (kind == "thunder") s = Mathf.Clamp((low * 3f + noise * Mathf.Exp(-t * 6f)) * Mathf.Exp(-t * 0.9f), -1f, 1f);
            if (kind == "whisper") s = (noise - low) * 0.25f * Mathf.Max(0f, Mathf.Sin(t * 17f) * Mathf.Sin(t * 3.1f));
            data[i] = s;
        }
        var clip = AudioClip.Create(kind, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public static AudioSource Play(GameObject on, string kind, float seconds, bool loop, float volume, float spatial = 0f)
    {
        var a = on.AddComponent<AudioSource>();
        a.clip = Sound(kind, seconds);
        a.loop = loop;
        a.volume = volume;
        a.spatialBlend = spatial;
        a.Play();
        return a;
    }
}

public static class Cosmetics
{
    public static readonly string[] Names = { "None", "Santa hat", "Crown", "Horns", "Glasses", "Top hat", "Halo" };
}
