using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Plays one of the Eternal Hell models' own animation, fast and jerky.
public class ModelMonster : MonoBehaviour
{
    public AnimationClip clip;
    PlayableGraph graph;
    AnimationClipPlayable playable;
    double time;

    void Start()
    {
        var model = transform.GetChild(0).gameObject;
        if (!clip) return;
        if (clip.legacy)
        {
            var old = model.GetComponentInChildren<Animation>();
            if (!old) old = model.AddComponent<Animation>();
            old.AddClip(clip, "move");
            clip.wrapMode = WrapMode.Loop;
            old["move"].speed = 1.6f;
            old.Play("move");
            return;
        }
        var animator = model.GetComponentInChildren<Animator>();
        if (!animator) animator = model.AddComponent<Animator>();
        playable = AnimationPlayableUtilities.PlayClip(animator, clip, out graph);
    }

    void Update()
    {
        if (!graph.IsValid()) return;
        // speed jumps between slow creeping and violent thrashing
        float speed = Mathf.PerlinNoise(Time.time * 1.3f, transform.GetSiblingIndex()) > 0.55f ? 3.5f : 0.8f;
        time = (time + Time.deltaTime * speed) % Mathf.Max(clip.length, 0.1f);
        playable.SetTime(time);
        playable.SetSpeed(0);
    }

    void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
}
