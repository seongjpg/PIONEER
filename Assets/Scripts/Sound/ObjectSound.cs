using Pioneer.UI;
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
            if (interactionClip == null) return;
            var audio = GameManager.Instance?.Audio;
            if (audio != null) audio.PlaySfx(interactionClip, audioSource);
            else audioSource.PlayOneShot(interactionClip); // 맵 씬 단독 실행
        }
    }
}
