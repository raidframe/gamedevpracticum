using UnityEngine;

namespace ComputerRepairKiosk
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class ComponentSounds : MonoBehaviour
    {
        [System.Serializable]
        private sealed class Cue
        {
            public AudioClip[] clips = System.Array.Empty<AudioClip>();
            [Range(0, 1)] public float volume = 0.35f;
            private int last = -1;

            public void Play(AudioSource source, float strength = 1f)
            {
                if (clips.Length == 0 || !source.isActiveAndEnabled) return;
                int index = Random.Range(0, clips.Length);
                if (index == last && clips.Length > 1)
                    index = (last + Random.Range(1, clips.Length)) % clips.Length;
                if (clips[index] == null) return;
                last = index;
                source.pitch = Random.Range(0.985f, 1.015f);
                source.PlayOneShot(clips[index], volume * strength * Random.Range(0.94f, 1f));
            }
        }

        [System.Serializable]
        private struct CueOverride
        {
            public string compatibilityId;
            public Cue sound;
        }

        [SerializeField] private Cue pickup, release, throwSound, detach, install;
        [SerializeField] private CueOverride[] installOverrides, detachOverrides, pickupOverrides;
        [SerializeField] private string panelCompatibilityId;
        [SerializeField] private Cue panelRemove, panelInstall;
        [SerializeField] private Collider floor;
        [SerializeField] private Cue benchImpact, floorImpact, panelImpact;
        private AudioSource source;

        private void Awake() => source = GetComponent<AudioSource>();

        private static Cue Select(CueOverride[] overrides, PhysicalPart part, Cue fallback)
        {
            foreach (var entry in overrides)
                if (entry.compatibilityId == part.CompatibilityId)
                    return entry.sound;
            return fallback;
        }

        internal void Grab(PhysicalPart part, bool mounted)
        {
            if (!mounted) Select(pickupOverrides, part, pickup).Play(source);
            else if (part.CompatibilityId == panelCompatibilityId) panelRemove.Play(source);
            else Select(detachOverrides, part, detach).Play(source);
        }

        internal void Install(PhysicalPart part)
        {
            if (part.CompatibilityId == panelCompatibilityId) panelInstall.Play(source);
            else Select(installOverrides, part, install).Play(source);
        }

        internal void Release(bool thrown) => (thrown ? throwSound : release).Play(source);

        internal void Impact(PhysicalPart part, Collider surface, float speed)
        {
            var cue = part.CompatibilityId == panelCompatibilityId ? panelImpact :
                surface == floor ? floorImpact : benchImpact;
            cue.Play(source, Mathf.Clamp(speed / 4f, 0.2f, 1f));
        }
    }
}
