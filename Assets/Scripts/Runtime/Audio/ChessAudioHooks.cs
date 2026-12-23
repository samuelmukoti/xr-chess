using UnityEngine;

namespace XRChess.Audio
{
    /// <summary>
    /// Spatial audio hooks for pickup, place, capture, check, and game over.
    /// Clips are optional; methods are safe no-ops when unset.
    /// </summary>
    public class ChessAudioHooks : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] AudioClip pickupClip;
        [SerializeField] AudioClip placeClip;
        [SerializeField] AudioClip captureClip;
        [SerializeField] AudioClip checkClip;
        [SerializeField] AudioClip gameOverClip;

        void Awake()
        {
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.spatialBlend = 1f;
                source.playOnAwake = false;
            }
        }

        public void PlayPickup(Vector3 worldPos) => Play(pickupClip, worldPos);
        public void PlayPlace(Vector3 worldPos) => Play(placeClip, worldPos);
        public void PlayCapture(Vector3 worldPos) => Play(captureClip, worldPos);
        public void PlayCheck(Vector3 worldPos) => Play(checkClip, worldPos);
        public void PlayGameOver(Vector3 worldPos) => Play(gameOverClip, worldPos);

        void Play(AudioClip clip, Vector3 worldPos)
        {
            if (clip == null || source == null) return;
            source.transform.position = worldPos;
            source.PlayOneShot(clip);
        }
    }
}
