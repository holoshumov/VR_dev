using UnityEngine;
using UnityEngine.InputSystem;

namespace Lab1
{
    /// <summary>
    /// Керування гравцем: WASD/стрілки — рух по площині XZ, Space — стрибок.
    /// Рух виконується фізикою через швидкість Rigidbody, падіння — за рахунок гравітації.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour
    {
        /// <summary>Швидкість руху, м/с.</summary>
        public float moveSpeed = 5f;

        /// <summary>Сила (імпульс) стрибка.</summary>
        public float jumpForce = 5f;

        /// <summary>Додатковий запас довжини променя для перевірки «чи стоїмо на землі».</summary>
        public float groundCheckExtra = 0.1f;

        /// <summary>
        /// Для тестів: якщо не нуль — використовується замість клавіатури
        /// (x — вліво/вправо, y — вперед/назад).
        /// </summary>
        public Vector2 MoveInputOverride { get; set; }

        /// <summary>Стартова позиція гравця (запам'ятовується в Awake).</summary>
        public Vector3 SpawnPosition { get; private set; }

        private Rigidbody rb;
        private Collider bodyCollider;
        private bool jumpRequested;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            bodyCollider = GetComponent<Collider>();
            SpawnPosition = transform.position;
        }

        private void Update()
        {
            // Натискання клавіш читаємо в Update (кожен кадр), а фізику застосовуємо у FixedUpdate.
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                jumpRequested = true;
            }
        }

        private void FixedUpdate()
        {
            Vector2 input = ReadMoveInput();

            // Змінюємо лише горизонтальну швидкість, вертикальну (Y) залишає гравітація.
            Vector3 velocity = rb.linearVelocity;
            velocity.x = input.x * moveSpeed;
            velocity.z = input.y * moveSpeed;
            rb.linearVelocity = velocity;

            if (jumpRequested)
            {
                jumpRequested = false;
                Jump();
            }
        }

        /// <summary>Повертає напрямок руху з тестового значення або з клавіатури.</summary>
        private Vector2 ReadMoveInput()
        {
            if (MoveInputOverride != Vector2.zero)
            {
                return Vector2.ClampMagnitude(MoveInputOverride, 1f);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return Vector2.zero; // клавіатури немає (наприклад, у batchmode)
            }

            float x = 0f;
            float y = 0f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;

            // normalized — щоб по діагоналі гравець не рухався швидше.
            return new Vector2(x, y).normalized;
        }

        /// <summary>Перевіряє променем вниз, чи стоїть гравець на землі.</summary>
        public bool IsGrounded()
        {
            float halfHeight = bodyCollider != null ? bodyCollider.bounds.extents.y : 0.5f;
            return Physics.Raycast(transform.position, Vector3.down, halfHeight + groundCheckExtra,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Стрибок угору (тільки якщо гравець на землі).</summary>
        public void Jump()
        {
            if (!IsGrounded())
            {
                return;
            }

            Vector3 velocity = rb.linearVelocity;
            velocity.y = 0f;
            rb.linearVelocity = velocity;
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }

        /// <summary>Повертає гравця на стартову позицію і зупиняє його.</summary>
        public void Respawn()
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = SpawnPosition;
            transform.position = SpawnPosition;
        }
    }
}
