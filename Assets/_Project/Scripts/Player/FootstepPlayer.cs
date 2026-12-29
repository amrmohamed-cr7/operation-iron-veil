using UnityEngine;

namespace IronVeil.Player
{
    /// <summary>
    /// Plays a footstep clip every configured distance travelled while grounded. Clips are real
    /// CC0 recordings listed in CREDITS.md; if none are assigned the component stays silent
    /// instead of pretending audio exists.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class FootstepPlayer : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip[] clips;
        [SerializeField] private float distancePerStep = 2.1f;
        [SerializeField] private Vector2 volumeRange = new Vector2(0.25f, 0.4f);
        [SerializeField] private Vector2 pitchRange = new Vector2(0.94f, 1.06f);

        private float _accumulatedDistance;
        private int _lastIndex = -1;

        private void Awake()
        {
            if (motor == null)
            {
                motor = GetComponentInParent<PlayerMotor>();
            }

            if (source == null)
            {
                source = GetComponent<AudioSource>();
            }

            if (motor == null || source == null || clips == null || clips.Length == 0)
            {
                enabled = false;
            }
        }

        private void Update()
        {
            if (!motor.IsGrounded || motor.PlanarSpeed < 0.35f)
            {
                return;
            }

            _accumulatedDistance += motor.PlanarSpeed * Time.deltaTime;
            if (_accumulatedDistance < distancePerStep)
            {
                return;
            }

            _accumulatedDistance = 0f;
            PlayOneShot();
        }

        private void PlayOneShot()
        {
            if (clips.Length == 0)
            {
                return;
            }

            int index = Random.Range(0, clips.Length);
            if (clips.Length > 1 && index == _lastIndex)
            {
                index = (index + 1) % clips.Length;
            }

            _lastIndex = index;
            source.pitch = Random.Range(pitchRange.x, pitchRange.y);
            source.PlayOneShot(clips[index], Random.Range(volumeRange.x, volumeRange.y));
        }
    }
}
