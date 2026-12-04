using UnityEngine;

namespace Lab1
{
    /// <summary>
    /// Обробка зіткнень гравця: ящики (Obstacle), небезпечна зона (Hazard)
    /// і збір деталей (Collectible, тригер).
    /// </summary>
    public class PlayerCollisionHandler : MonoBehaviour
    {
        private PlayerController controller;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
        }

        // Викликається, коли колайдер гравця вдаряється у звичайний (не тригер) колайдер.
        private void OnCollisionEnter(Collision collision)
        {
            GameObject other = collision.collider.gameObject;

            if (other.CompareTag(Tags.Obstacle))
            {
                ObstacleReaction reaction = other.GetComponentInParent<ObstacleReaction>();
                if (reaction != null)
                {
                    reaction.Hit();
                }
            }
            else if (other.CompareTag(Tags.Hazard))
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.RegisterHazardHit();
                }

                if (controller != null)
                {
                    controller.Respawn();
                }
            }
        }

        // Викликається, коли гравець входить у колайдер-тригер (isTrigger = true).
        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(Tags.Collectible))
            {
                Collectible collectible = other.GetComponentInParent<Collectible>();
                if (collectible != null)
                {
                    collectible.Collect();
                }
            }
        }
    }
}
