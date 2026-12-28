using System.Collections.Generic;
using UnityEngine;

// Tall, thin, twitching, too many teeth.
public class Monster : MonoBehaviour
{
    Transform jaw, skull;
    readonly List<Transform> arms = new List<Transform>();

    Material eyeSkin;

    public static Monster Spawn(Transform parent, Vector3 pos, Material eyeSkin)
    {
        var g = new GameObject("Monster");
        g.transform.SetParent(parent);
        g.transform.position = pos;
        var m = g.AddComponent<Monster>();
        m.eyeSkin = eyeSkin;
        m.Build();
        return m;
    }

    // Eternal Hell: one of your own monster models.
    public static Monster Spawn(Transform parent, Vector3 pos, GameObject template, AnimationClip clip)
    {
        var g = new GameObject("Monster");
        g.transform.SetParent(parent);
        g.transform.position = pos;
        var body = Instantiate(template, g.transform);
        body.SetActive(true);
        g.AddComponent<ModelMonster>().clip = clip;
        var m = g.AddComponent<Monster>();
        Make.Play(g, "growl", 3f, true, 1f, 1f).maxDistance = 25f;
        return m;
    }

    void Build()
    {
        Material skin = Make.Mat(new Color(0.05f, 0.03f, 0.04f), Make.Tex("carpet", Color.white, Color.gray)), bone = Make.Mat(new Color(0.8f, 0.75f, 0.6f));
        Material mouth = Make.Mat(new Color(0.35f, 0f, 0f));
        Transform Part(PrimitiveType t, Transform p, Vector3 at, Vector3 size, Material mat) => Make.Shape(t, p, at, size, mat).transform;
        Part(PrimitiveType.Capsule, transform, new Vector3(0, 1.55f, 0), new Vector3(0.32f, 0.55f, 0.22f), skin);
        for (int i = 0; i < 5; i++) Part(PrimitiveType.Cube, transform, new Vector3(0, 1.3f + i * 0.13f, 0.11f), new Vector3(0.28f, 0.025f, 0.03f), bone);
        foreach (float x in new[] { -0.12f, 0.12f }) Part(PrimitiveType.Capsule, transform, new Vector3(x, 0.55f, 0), new Vector3(0.11f, 0.56f, 0.11f), skin);
        skull = Part(PrimitiveType.Sphere, transform, new Vector3(0, 2.3f, 0.08f), Vector3.one, skin);
        skull.localScale = Vector3.one;
        skull.GetComponent<Renderer>().enabled = false;
        Part(PrimitiveType.Sphere, skull, new Vector3(0, 0.08f, 0), new Vector3(0.36f, 0.46f, 0.34f), skin);
        foreach (float x in new[] { -0.09f, 0.09f }) Part(PrimitiveType.Quad, skull, new Vector3(x, 0.12f, 0.19f), new Vector3(0.17f, 0.11f, 1), eyeSkin).localRotation = Quaternion.Euler(0, 180, 0);
        Part(PrimitiveType.Quad, transform, new Vector3(0, 1.7f, 0.135f), new Vector3(0.24f, 0.16f, 1), eyeSkin).localRotation = Quaternion.Euler(0, 180, 0);
        Part(PrimitiveType.Sphere, skull, new Vector3(0, -0.08f, 0.1f), new Vector3(0.24f, 0.16f, 0.16f), mouth);
        jaw = new GameObject("Jaw").transform;
        jaw.SetParent(skull, false);
        jaw.localPosition = new Vector3(0, -0.12f, 0.05f);
        Part(PrimitiveType.Cube, jaw, new Vector3(0, -0.04f, 0.09f), new Vector3(0.2f, 0.035f, 0.14f), skin);
        for (int i = 0; i < 8; i++)
        {
            float x = -0.085f + i * 0.0243f, len = i % 3 == 0 ? 0.09f : 0.055f;
            Part(PrimitiveType.Cube, skull, new Vector3(x, -0.04f - len / 2, 0.175f), new Vector3(0.012f, len, 0.012f), bone);
            Part(PrimitiveType.Cube, jaw, new Vector3(x, len / 2 - 0.03f, 0.155f), new Vector3(0.012f, len, 0.012f), bone);
        }
        foreach (float x in new[] { -0.22f, 0.22f })
        {
            var arm = new GameObject("Arm").transform;
            arm.SetParent(transform, false);
            arm.localPosition = new Vector3(x, 1.95f, 0);
            arms.Add(arm);
            Part(PrimitiveType.Capsule, arm, new Vector3(0, -0.7f, 0), new Vector3(0.08f, 0.7f, 0.08f), skin);
            for (int f = -1; f <= 1; f++) Part(PrimitiveType.Cube, arm, new Vector3(f * 0.05f, -1.52f, 0.03f), new Vector3(0.018f, 0.25f, 0.018f), bone).localRotation = Quaternion.Euler(-20, 0, f * 18);
        }
        Make.Play(gameObject, "growl", 3f, true, 1f, 1f).maxDistance = 25f;
    }

    void Update()
    {
        if (!skull) return;   // model monsters are moved by ModelMonster
        float t = Time.time;
        bool twitch = Mathf.PerlinNoise(t * 3f, 0) > 0.65f;
        skull.localRotation = Quaternion.Euler(Mathf.Sin(t * 2) * 8, 0, twitch ? Mathf.Sin(t * 60) * 35 : 15);
        jaw.localRotation = Quaternion.Euler(20 + Mathf.PerlinNoise(t * 5, 1) * 35, 0, 0);
        for (int i = 0; i < arms.Count; i++) arms[i].localRotation = Quaternion.Euler(Mathf.Sin(t * 5 + i * 3.14f) * 35 - 15, 0, i == 0 ? -8 : 8);
    }
}
