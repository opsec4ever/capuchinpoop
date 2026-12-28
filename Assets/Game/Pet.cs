using UnityEngine;
using UnityEngine.XR;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class Pet : MonoBehaviour
{
    public VRPlayer player;
    public Transform head, leftArm, rightArm, eyes;
    public float followDistance = 1.3f, walkSpeed = 2f;

    enum State { Follow, Held, Thrown, Dance, Nod, Shake }
    State state = State.Follow;
    float timer, happy;
    int holder;
    readonly bool[] wasGrip = new bool[2];
    bool wasA, wasB, wasX;
    Rigidbody body;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    KeywordRecognizer voice;
#endif

    void Awake() => body = GetComponent<Rigidbody>();

    void Start()
    {
        body.isKinematic = true;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        voice = new KeywordRecognizer(new[] { "pip dance", "pip nod", "pip no", "pip come here", "good boy" });
        voice.OnPhraseRecognized += e =>
        {
            if (e.text == "pip dance") Act(State.Dance, 5f);
            else if (e.text == "pip nod") Act(State.Nod, 2f);
            else if (e.text == "pip no") Act(State.Shake, 2f);
            else if (e.text == "good boy") happy = 2f;
            else Come();
        };
        voice.Start();
#endif
    }

    void OnDestroy()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        voice?.Dispose();
#endif
    }

    void Act(State s, float seconds)
    {
        if (state == State.Held || state == State.Thrown) return;
        state = s;
        timer = seconds;
    }

    internal void Come()
    {
        if (state == State.Held) return;
        body.isKinematic = true;
        Vector3 f = Vector3.ProjectOnPlane(player.head.forward, Vector3.up).normalized;
        transform.position = player.head.position + f * followDistance;
        state = State.Follow;
    }

    static bool Button(InputDevice d, InputFeatureUsage<bool> u) => d.TryGetFeatureValue(u, out var v) && v;

    void Update()
    {
        for (int i = 0; i < 2; i++) Hand(i);

        bool a = Button(player.Device(1), CommonUsages.primaryButton);
        bool b = Button(player.Device(1), CommonUsages.secondaryButton);
        bool x = Button(player.Device(0), CommonUsages.primaryButton);
        if (a && !wasA) Act(State.Dance, 5f);
        if (b && !wasB) Act(State.Nod, 2f);
        if (x && !wasX) Act(State.Shake, 2f);
        wasA = a; wasB = b; wasX = x;

        if (state == State.Follow) Follow();
        if (state == State.Thrown)
        {
            timer += Time.deltaTime;
            if ((timer > 1f && body.linearVelocity.magnitude < 0.2f) || transform.position.y < -5f) Come();
        }
        else if (state >= State.Dance && (timer -= Time.deltaTime) <= 0f) state = State.Follow;
        Animate();
    }

    void Hand(int i)
    {
        Vector3 hand = player.hands[i].position;
        bool grip = Button(player.Device(i), CommonUsages.gripButton);
        if (grip && !wasGrip[i] && state != State.Held && Vector3.Distance(hand, transform.position) < 0.45f)
        {
            state = State.Held;
            holder = i;
            body.isKinematic = true;
        }
        if (state == State.Held && holder == i)
        {
            transform.position = hand + Vector3.down * 0.3f;
            if (!grip)
            {
                state = State.Thrown;
                timer = 0f;
                body.isKinematic = false;
                body.linearVelocity = player.HandVelocity[i];
            }
        }
        else if (Vector3.Distance(hand, head.position) < 0.25f && player.HandVelocity[i].magnitude > 0.15f)
        {
            happy = 0.6f;
            player.Device(i).SendHapticImpulse(0, 0.15f, 0.05f);
        }
        wasGrip[i] = grip;
    }

    void Follow()
    {
        Vector3 p = transform.position;
        Vector3 to = Vector3.ProjectOnPlane(player.head.position - p, Vector3.up);
        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 6f * Time.deltaTime);
        if (to.magnitude > 15f) { Come(); return; }
        if (to.magnitude > followDistance &&
            !Physics.Raycast(p + Vector3.up * 0.3f, to.normalized, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            p += to.normalized * walkSpeed * Time.deltaTime;
        if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var ground, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            p.y = Mathf.MoveTowards(p.y, ground.point.y, 4f * Time.deltaTime);
        transform.position = p;
    }

    void Animate()
    {
        float t = Time.time;
        happy = Mathf.Max(0f, happy - Time.deltaTime);
        head.localRotation = Quaternion.Euler(
            state == State.Nod ? Mathf.Sin(t * 10f) * 20f : 0f,
            state == State.Shake ? Mathf.Sin(t * 10f) * 30f : 0f,
            happy > 0f ? Mathf.Sin(t * 6f) * 10f : 0f);
        eyes.localScale = new Vector3(1f, happy > 0f ? 0.2f : 1f, 1f);
        bool dance = state == State.Dance;
        float raise = dance ? 140f + Mathf.Sin(t * 9f) * 40f : state == State.Held ? 160f : 15f;
        leftArm.localRotation = Quaternion.Euler(0f, 0f, -raise);
        rightArm.localRotation = Quaternion.Euler(0f, 0f, dance ? 280f - raise : raise);
    }
}
