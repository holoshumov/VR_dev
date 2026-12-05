using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace Lab4
{
    /// <summary>
    /// Читає суглоби пальців однієї руки з XRHandSubsystem (пакет XR Hands) і щокадру рахує:
    /// силу щипка (0..1) і поточний жест (HandGestureMath).
    /// Працює і з реальним трекінгом (OpenXR Hand Tracking на Quest), і з руками XR Interaction Simulator
    /// (симулятор реєструє власний XRHandSubsystem).
    /// </summary>
    public class HandGestureReader : MonoBehaviour
    {
        [Tooltip("Яку руку читаємо.")]
        public Handedness handedness = Handedness.Right;

        /// <summary>Чи відстежується рука зараз.</summary>
        public bool IsTracked { get; private set; }

        /// <summary>Сила щипка 0..1.</summary>
        public float PinchStrength { get; private set; }

        /// <summary>Поточний жест.</summary>
        public HandGesture CurrentGesture { get; private set; } = HandGesture.None;

        /// <summary>Скільки разів змінювався жест (для тестів/статистики).</summary>
        public int GestureChangeCount { get; private set; }

        /// <summary>Подія: жест змінився (новий жест).</summary>
        public event Action<HandGesture> GestureChanged;

        private XRHandSubsystem subsystem;
        private static readonly List<XRHandSubsystem> Subsystems = new List<XRHandSubsystem>();

        private void Update()
        {
            if (subsystem == null || !subsystem.running)
                subsystem = FindRunningSubsystem();

            if (subsystem == null)
            {
                ApplyNotTracked();
                return;
            }

            XRHand hand = handedness == Handedness.Left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked || !TryReadJoints(hand, out HandJointPositions joints))
            {
                ApplyNotTracked();
                return;
            }

            // Пози суглобів задані відносно XR Origin, а він стоїть рівно, тому «вгору» = Vector3.up.
            ApplyJoints(joints, Vector3.up);
        }

        /// <summary>Перший запущений XRHandSubsystem (реальний OpenXR або симулятор).</summary>
        private static XRHandSubsystem FindRunningSubsystem()
        {
            SubsystemManager.GetSubsystems(Subsystems);
            foreach (XRHandSubsystem s in Subsystems)
            {
                if (s.running)
                    return s;
            }
            return null;
        }

        /// <summary>Бере позиції потрібних суглобів. Якщо хоч один суглоб недоступний — false.</summary>
        private static bool TryReadJoints(XRHand hand, out HandJointPositions j)
        {
            j = default;
            bool ok = true;
            ok &= TryGet(hand, XRHandJointID.Wrist, out j.wrist);
            ok &= TryGet(hand, XRHandJointID.ThumbMetacarpal, out j.thumbMetacarpal);
            ok &= TryGet(hand, XRHandJointID.ThumbProximal, out j.thumbProximal);
            ok &= TryGet(hand, XRHandJointID.ThumbTip, out j.thumbTip);
            ok &= TryGet(hand, XRHandJointID.IndexProximal, out j.indexProximal);
            ok &= TryGet(hand, XRHandJointID.IndexTip, out j.indexTip);
            ok &= TryGet(hand, XRHandJointID.MiddleProximal, out j.middleProximal);
            ok &= TryGet(hand, XRHandJointID.MiddleTip, out j.middleTip);
            ok &= TryGet(hand, XRHandJointID.RingProximal, out j.ringProximal);
            ok &= TryGet(hand, XRHandJointID.RingTip, out j.ringTip);
            ok &= TryGet(hand, XRHandJointID.LittleProximal, out j.littleProximal);
            ok &= TryGet(hand, XRHandJointID.LittleTip, out j.littleTip);
            return ok;
        }

        private static bool TryGet(XRHand hand, XRHandJointID id, out Vector3 position)
        {
            if (hand.GetJoint(id).TryGetPose(out Pose pose))
            {
                position = pose.position;
                return true;
            }
            position = Vector3.zero;
            return false;
        }

        /// <summary>
        /// Обробка готових позицій суглобів. Публічний, щоб тести могли подати синтетичну позу без шолома.
        /// </summary>
        public void ApplyJoints(HandJointPositions joints, Vector3 up)
        {
            IsTracked = true;
            PinchStrength = HandGestureMath.PinchStrength(joints.thumbTip, joints.indexTip);
            SetGesture(HandGestureMath.Classify(joints, up));
        }

        private void ApplyNotTracked()
        {
            IsTracked = false;
            PinchStrength = 0f;
            SetGesture(HandGesture.None);
        }

        private void SetGesture(HandGesture gesture)
        {
            if (gesture == CurrentGesture)
                return;

            CurrentGesture = gesture;
            GestureChangeCount++;
            GestureChanged?.Invoke(gesture);
        }
    }
}
