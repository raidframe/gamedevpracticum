using UnityEngine;

namespace ComputerRepairKiosk
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class UiSounds : MonoBehaviour
    {
        [SerializeField] private AudioClip button, open, close, objective;
        private AudioSource source;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.ignoreListenerPause = true;
        }

        public void Click() => Play(button);
        internal void Open() => Play(open);
        internal void Close() => Play(close);

        internal void CompleteStep()
        {
            if (!source.isPlaying && !AudioListener.pause) Play(objective, .12f);
        }

        private void Play(AudioClip clip, float delay = 0f)
        {
            if (clip == null) return;
            source.Stop();
            source.clip = clip;
            if (delay > 0) source.PlayDelayed(delay);
            else source.Play();
        }
    }
}
