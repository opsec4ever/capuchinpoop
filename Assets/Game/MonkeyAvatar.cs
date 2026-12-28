using System.Linq;
using UnityEngine;

// Drives your glb model: arms follow the hands, eyes and mouth react to your voice.
public class MonkeyAvatar
{
    public readonly Transform root;
    readonly Transform headBone, eyeL, eyeR, mouth;
    readonly Transform[] upper = new Transform[2], lower = new Transform[2], hand = new Transform[2];
    readonly Vector3 eyeOffset, eyeScale;
    readonly Quaternion headRest;
    readonly Renderer[] renderers;
    readonly TextMesh tag;
    readonly Transform hats;
    readonly bool own;
    readonly Transform[][] fingers = new Transform[2][];
    readonly Quaternion[][] fingerRest = new Quaternion[2][];
    readonly Vector3[][] fingerAxis = new Vector3[2][];
    readonly Quaternion[] handOffset = new Quaternion[2];

    public MonkeyAvatar(GameObject prefab, bool own, Mesh armsOnly = null)
    {
        this.own = own;
        root = new GameObject(own ? "MyAvatar" : "MirrorAvatar").transform;
        var model = Object.Instantiate(prefab, root);
        var bones = model.GetComponentsInChildren<Transform>();
        Transform Bone(string n) => bones.First(b => b.name.StartsWith(n));
        headBone = Bone("head_");
        eyeL = Bone("eye_L"); eyeR = Bone("eye_R");
        for (int i = 0; i < 2; i++)
        {
            string s = i == 0 ? "_L" : "_R";
            upper[i] = Bone("upperarm" + s); lower[i] = Bone("lowerarm" + s); hand[i] = Bone("hand" + s);
        }
        renderers = model.GetComponentsInChildren<Renderer>();
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            r.updateWhenOffscreen = true;
            if (own && armsOnly) r.sharedMesh = armsOnly;   // no chest or stomach in your own view
        }
        for (int i = 0; i < 2; i++)
        {
            string s = i == 0 ? "_L" : "_R";
            var names = new[] { "index1", "index2", "index3", "pinkie1", "pinkie2", "pinkie3", "thumb1", "thumb2", "thumb3" };
            fingers[i] = names.Select(n => Bone(n + s)).ToArray();
            var f = fingers[i];
            Vector3 along = ((f[0].position + f[3].position) / 2f - hand[i].position).normalized;
            Vector3 palm = Vector3.Cross(f[0].position - f[3].position, along).normalized;
            if (Vector3.Dot(palm, f[8].position - hand[i].position) < 0) palm = -palm;
            handOffset[i] = Quaternion.Inverse(Quaternion.LookRotation(along, -palm)) * hand[i].rotation;
            fingerRest[i] = f.Select(b => b.localRotation).ToArray();
            fingerAxis[i] = f.Select(b => b.InverseTransformDirection(Vector3.Cross(along, palm).normalized)).ToArray();
        }
        Vector3 eyes = (eyeL.position + eyeR.position) / 2f;
        eyeOffset = eyes - root.position;
        eyeScale = eyeL.localScale;
        headRest = headBone.rotation;
        mouth = Make.Shape(PrimitiveType.Sphere, null, eyes + new Vector3(0, -0.092f, 0.085f), new Vector3(0.08f, 0.008f, 0.02f), Make.Mat(new Color(0.12f, 0.02f, 0.03f))).transform;
        mouth.SetParent(headBone, true);
        hats = new GameObject("Cosmetic").transform;
        hats.position = eyes;
        hats.SetParent(headBone, true);
        if (!own) tag = Make.Text(root, eyeOffset + Vector3.up * 0.4f, "", 0.015f);
    }

    public void SetColor(Color c)
    {
        foreach (var r in renderers)
            foreach (var m in r.materials)
                if (m.name.Contains("Body"))
                {
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);
                    if (m.HasProperty("_Color")) m.color = c;
                }
    }

    public void SetName(string name) { if (tag) tag.text = name; }

    public void Wear(int cosmetic)
    {
        foreach (Transform old in hats) Object.Destroy(old.gameObject);
        Make.Cosmetic(hats, cosmetic);
    }

    public void Pose(Vector3 headPos, Quaternion headRot, Vector3 left, Vector3 right, float voice,
        Quaternion leftRot, Quaternion rightRot, Vector3 leftCurl, Vector3 rightCurl)
    {
        var yaw = Quaternion.Euler(0, headRot.eulerAngles.y, 0);
        root.SetPositionAndRotation(headPos - yaw * eyeOffset, yaw);
        headBone.rotation = headRot * headRest;
        eyeL.localScale = eyeR.localScale = eyeScale * (1f + voice * 0.6f);
        mouth.localScale = new Vector3(0.08f, (0.008f + voice * 0.06f) / Mathf.Max(headBone.localScale.y, 0.001f), 0.02f);
        for (int i = 0; i < 2; i++)
        {
            Reach(i, i == 0 ? left : right);
            hand[i].rotation = (i == 0 ? leftRot : rightRot) * Quaternion.LookRotation(Vector3.forward, i == 0 ? Vector3.left : Vector3.right) * handOffset[i];
            var curl = i == 0 ? leftCurl : rightCurl;
            for (int f = 0; f < 9; f++)
            {
                float angle = f < 3 ? curl.x * 70f : f < 6 ? curl.y * 70f : curl.z * 35f;
                fingers[i][f].localRotation = fingerRest[i][f] * Quaternion.AngleAxis(angle, fingerAxis[i][f]);
            }
        }
        if (tag) tag.transform.rotation = Quaternion.LookRotation(tag.transform.position - Camera.main.transform.position);
        if (own) headBone.localScale = Vector3.one * 0.001f; // never block your own view
    }

    void Reach(int i, Vector3 target)
    {
        Vector3 a = upper[i].position;
        float l1 = Vector3.Distance(a, lower[i].position), l2 = Vector3.Distance(lower[i].position, hand[i].position);
        Vector3 dir = (target - a).normalized;
        float d = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.001f);
        float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        Vector3 pole = root.rotation * new Vector3(i == 0 ? -1f : 1f, -1f, -0.5f);
        Vector3 bend = Vector3.ProjectOnPlane(pole, dir).normalized;
        Vector3 elbow = a + (dir * cos + bend * Mathf.Sqrt(1f - cos * cos)) * l1;
        upper[i].rotation = Quaternion.FromToRotation(lower[i].position - a, elbow - a) * upper[i].rotation;
        lower[i].rotation = Quaternion.FromToRotation(hand[i].position - lower[i].position, target - lower[i].position) * lower[i].rotation;
    }
}
