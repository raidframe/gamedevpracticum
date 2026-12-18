using UnityEngine;

namespace ComputerRepairKiosk
{
    [RequireComponent(typeof(AudioSource))]
    [DisallowMultipleComponent]
    public sealed class AmbientSound : MonoBehaviour
    {
        [SerializeField] private AudioClip[] clips = System.Array.Empty<AudioClip>();
        [SerializeField, Tooltip("Minimum and maximum seconds before the first sound.")]
        private Vector2 initialDelay = new(1f, 10f);
        [SerializeField, Tooltip("Minimum and maximum seconds of silence after each clip.")]
        private Vector2 interval = new(15f, 40f);
        [SerializeField, Tooltip("Minimum and maximum multipliers for the Audio Source volume.")]
        private Vector2 volume = new(.75f, 1f);
        [SerializeField, Tooltip("Minimum and maximum playback pitch.")]
        private Vector2 pitch = new(.97f, 1.03f);

        private AudioSource source;
        private float remaining;
        private int lastIndex = -1;

        private void Awake() => source = GetComponent<AudioSource>();

        private void OnEnable() => remaining = Sample(initialDelay);

        private void Update()
        {
            if (AudioListener.pause || Time.timeScale == 0f || !source.isActiveAndEnabled ||
                source.isPlaying || clips.Length == 0) return;

            remaining -= Time.deltaTime;
            if (remaining > 0f) return;

            remaining = Mathf.Max(.1f, Sample(interval));
            int index = Random.Range(0, clips.Length);
            if (index == lastIndex && clips.Length > 1)
                index = (index + Random.Range(1, clips.Length)) % clips.Length;

            if (clips[index] == null) return;
            lastIndex = index;
            source.pitch = Mathf.Clamp(Sample(pitch), .1f, 3f);
            source.PlayOneShot(clips[index], Mathf.Clamp01(Sample(volume)));
        }

        private static float Sample(Vector2 range) => Random.Range(range.x, range.y);
    }
}
