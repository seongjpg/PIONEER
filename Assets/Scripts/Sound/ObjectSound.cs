using UnityEngine;

namespace Pioneer.Sound
{
    [RequireComponent(typeof(AudioSource))]
    public class ObjectSound : MonoBehaviour
    {
        [SerializeField] private AudioClip interactionClip;

        private AudioSource audioSource;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
        }

        public void PlayInteractionSound()
        {
            if (interactionClip != null)
            {
                audioSource.PlayOneShot(interactionClip);
            }
        }
    }
}