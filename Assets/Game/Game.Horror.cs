using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// Eternal Hell (black fog, your song, your monsters and their voice) and the eerie Dreamcore extras.
public partial class Game
{
    readonly List<Transform> eyes = new List<Transform>(), figures = new List<Transform>();
    AudioSource music, drone, voices, voiceMouth;
    float unseen, scareTime, nextVoice, nextLine;
    bool flashlight, wasA;
    AudioClip whisper;
    Material vignetteMat;
    Transform faceEye, vignette;

    Transform EyeCard(Transform parent, Vector3 pos, float width)
    {
        var tex = eyeMat.mainTexture;
        return Make.Shape(PrimitiveType.Quad, parent, pos, new Vector3(width, width * tex.height / tex.width, 1), eyeMat).transform;
    }

    // A soft round or flame shaped texture, made once.
    static Texture2D Blob(System.Func<float, float, Color> paint)
    {
        var t = new Texture2D(64, 64) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) t.SetPixel(x, y, paint(x / 31.5f - 1f, y / 63f));
        t.Apply();
        return t;
    }

    // Retro look: lower resolution, rich but limited colours and dark corners.
    void Retro(bool on)
    {
        XRSettings.eyeTextureResolutionScale = on ? 0.65f : 1f;
        if (!vignetteMat)
            vignetteMat = Make.Mat(Color.white, Blob((x, y) => new Color(0.05f, 0, 0, Mathf.Clamp01((new Vector2(x, y * 2f - 1f).magnitude - 0.45f) * 1.3f))), 1, true);
    }
    void StartDream()
    {
        if (mode != Mode.LightsOut)   // Lights Out stays dark
        {
            Shader.SetGlobalVector("_Grade", new Vector4(0.6f, 0, 0, 0));
            Shader.SetGlobalVector("_MapTint", new Vector4(0.82f, 0.9f, 0.84f, 1));
            RenderSettings.fogColor = Camera.main.backgroundColor = new Color(0.66f, 0.72f, 0.66f);
            RenderSettings.fogDensity = 0.02f;
        }
        if (!drone) { drone = gameObject.AddComponent<AudioSource>(); drone.clip = Make.Sound("musicbox", 12f); drone.loop = true; drone.volume = 0.7f; }
        drone.Play();
        ambience.volume = 0.25f;
        // tall, still figures that are gone when you get close
        var black = Make.Mat(new Color(0.01f, 0.01f, 0.01f), null, 1, true);
        var white = Make.Mat(Color.white, null, 1, true);
        for (int i = 0; i < 5; i++)
        {
            var f = new GameObject("Figure").transform;
            f.SetParent(world);
            f.position = Ground(RandomSpot());
            Make.Shape(PrimitiveType.Capsule, f, new Vector3(0, 1.3f, 0), new Vector3(0.35f, 1.3f, 0.2f), black);
            Make.Shape(PrimitiveType.Sphere, f, new Vector3(0, 2.75f, 0), new Vector3(0.3f, 0.4f, 0.3f), black);
            foreach (float x in new[] { -0.06f, 0.06f }) Make.Shape(PrimitiveType.Sphere, f, new Vector3(x, 2.78f, 0.15f), Vector3.one * 0.035f, white);
            figures.Add(f);
        }
        for (int i = 0; i < 6; i++)
            eyes.Add(EyeCard(world, new Vector3(Mathf.Sin(i) * 26f, 7f + i, Mathf.Cos(i) * 26f), 2.5f));
    }

    void DreamEffects(Vector3 head, float dt)
    {
        foreach (var f in figures)
        {
            var to = head - f.position; to.y = 0;
            if (to.magnitude < 9f) f.position = Ground(RandomSpot());
            else f.rotation = Quaternion.LookRotation(to);
        }
        if (figures.Count == 0) return;
        foreach (var e in eyes)
            e.rotation = Quaternion.Slerp(e.rotation, Quaternion.LookRotation(e.position - head), dt * 0.4f);
    }

    Transform EyeCard(Transform parent, Vector3 pos, float width)
    {
        var tex = eyeMat.mainTexture;
        return Make.Shape(PrimitiveType.Quad, parent, pos, new Vector3(width, width * tex.height / tex.width, 1), eyeMat).transform;
    }

    void StartHell()
    {
        if (!music) { music = gameObject.AddComponent<AudioSource>(); music.clip = horrorSong; music.loop = true; }
        music.Play();
        ambience.volume = 0;
        Retro(true);
        Shader.SetGlobalVector("_Grade", new Vector4(1.3f, 24f, 0, 0));
        Shader.SetGlobalVector("_MapTint", new Vector4(0.11f, 0.11f, 0.12f, 1));
        RenderSettings.fogColor = Camera.main.backgroundColor = Color.black;
        RenderSettings.fogDensity = 0.13f;
        vignette = Make.Shape(PrimitiveType.Quad, player.head, new Vector3(0, 0, 0.3f), new Vector3(0.9f, 0.9f, 1), vignetteMat).transform;
        if (!voices)
        {
            var v = new GameObject("Voices"); v.transform.SetParent(transform);
            voices = v.AddComponent<AudioSource>(); voices.spatialBlend = 1f; voices.minDistance = 3f;
        }
        flashlight = false;
        torch.enabled = false;
        nextVoice = 6f;
        nextLine = 8f;
        hud.text = "Press A for your flashlight";
    }

    void StopHell()
    {
        if (music) music.Stop();
        if (voices) voices.Stop();
        if (drone) drone.Stop();
        if (vignette) Destroy(vignette.gameObject);
        XRSettings.eyeTextureResolutionScale = 1f;
        eyes.Clear(); figures.Clear();
        unseen = 0;
    }

    void HellEffects(Vector3 head, float dt)
    {
        // A button: flashlight on and off
        player.Device(1).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool a);
        if (a && !wasA)
        {
            flashlight = !flashlight;
            player.Device(1).SendHapticImpulse(0, 0.3f, 0.04f);
        }
        wasA = a;
        torch.enabled = flashlight;

        // the second and third monster arrive
        if ((clock > 30f && monsters.Count == 1) || (clock > 60f && monsters.Count == 2))
        {
            monsters.Add(SpawnHell(At(monsters.Count == 1 ? 1 : N - 2, monsters.Count == 1 ? N - 2 : 1)));
            scream.Play();
        }
        // sometimes one of them speaks
        if ((nextLine -= dt) <= 0f)
        {
            nextLine = Random.Range(11f, 24f);
            var speaker = monsters[Random.Range(0, monsters.Count)].gameObject;
            if (!voiceMouth || voiceMouth.gameObject != speaker)
            {
                voiceMouth = speaker.AddComponent<AudioSource>();
                voiceMouth.spatialBlend = 1f; voiceMouth.minDistance = 5f; voiceMouth.maxDistance = 45f;
            }
            voiceMouth.pitch = Random.Range(0.75f, 1f);
            voiceMouth.PlayOneShot(voiceLine);
        }
        // screams and whispers from somewhere around you
        if ((nextVoice -= dt) <= 0f)
        {
            nextVoice = Random.Range(7f, 16f);
            var side = Random.onUnitSphere; side.y = 0.1f;
            voices.transform.position = head + side.normalized * Random.Range(2f, 7f);
            voices.pitch = Random.Range(0.35f, 1.1f);
            if (!whisper) whisper = Make.Sound("whisper", 2f);
            voices.PlayOneShot(Random.value < 0.3f ? scream.clip : whisper);
        }

        // If you stop looking at the nearest one, it gets closer.
        Monster near = null;
        foreach (var m in monsters)
            if (!near || Vector3.Distance(m.transform.position, head) < Vector3.Distance(near.transform.position, head)) near = m;
        if (!near) return;
        Vector3 to = near.transform.position + Vector3.up * 1.5f - head;
        unseen = Vector3.Angle(player.head.forward, to) > 70f ? unseen + dt : 0f;
        if (unseen < 4f || to.magnitude < 9f) return;
        unseen = 0f;
        Vector3 behind = head - Vector3.ProjectOnPlane(player.head.forward, Vector3.up).normalized * 6f;
        var cell = CellOf(behind);
        if (blocked[cell.x, cell.y]) return;
        near.transform.position = Ground(At(cell.x, cell.y));
        scream.PlayOneShot(scream.clip, 0.5f);
    }

    // While caught: the face shakes in front of you and an eye fills your view.
    void Jumpscare()
    {
        scareTime += Time.deltaTime;
        foreach (var m in monsters)
            if (Vector3.Distance(m.transform.position, player.head.position) < 3f)
                m.transform.position += Random.insideUnitSphere * 0.025f;
        if (scareTime > 0.9f && !faceEye)
        {
            faceEye = EyeCard(player.head, new Vector3(0, 0, 0.35f), 1.1f);
            scream.Play();
        }
        if (faceEye) faceEye.localPosition = new Vector3(0, 0, 0.35f) + Random.insideUnitSphere * 0.015f;
    }
}
