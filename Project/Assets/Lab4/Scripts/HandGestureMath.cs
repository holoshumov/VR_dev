using System.Collections.Generic;
using UnityEngine;

namespace Lab4
{
    /// <summary>Жести, які розпізнає лабораторна 4.</summary>
    public enum HandGesture
    {
        None,       // нічого певного (напівзігнута рука, перехідна поза)
        OpenPalm,   // відкрита долоня: усі пальці випрямлені
        ThumbsUp,   // «клас»: кулак, великий палець вгору
        Pinch,      // щипок: кінчики великого і вказівного пальців торкаються
        Point,      // вказівний палець витягнутий, інші зігнуті (жест для Poke)
        Fist,       // кулак
    }

    /// <summary>
    /// Позиції потрібних суглобів однієї руки (в одній системі координат, напр. відносно XR Origin).
    /// Назви — як у XRHandJointID з пакета XR Hands.
    /// </summary>
    public struct HandJointPositions
    {
        public Vector3 wrist;
        public Vector3 thumbMetacarpal, thumbProximal, thumbTip;
        public Vector3 indexProximal, indexTip;
        public Vector3 middleProximal, middleTip;
        public Vector3 ringProximal, ringTip;
        public Vector3 littleProximal, littleTip;

        // Індекси суглобів у масиві з 26 елементів у порядку XRHandJointID (Wrist = 0, Palm = 1, ...).
        public const int JointCount = 26;
        public const int WristIndex = 0, ThumbMetacarpalIndex = 2, ThumbProximalIndex = 3, ThumbTipIndex = 5;
        public const int IndexProximalIndex = 7, IndexTipIndex = 10;
        public const int MiddleProximalIndex = 12, MiddleTipIndex = 15;
        public const int RingProximalIndex = 17, RingTipIndex = 20;
        public const int LittleProximalIndex = 22, LittleTipIndex = 25;

        /// <summary>Будує структуру з масиву 26 позицій (порядок XRHandJointID, як у XR Hands і в записах поз симулятора).</summary>
        public static HandJointPositions FromJointArray(IReadOnlyList<Vector3> p)
        {
            return new HandJointPositions
            {
                wrist = p[WristIndex],
                thumbMetacarpal = p[ThumbMetacarpalIndex], thumbProximal = p[ThumbProximalIndex], thumbTip = p[ThumbTipIndex],
                indexProximal = p[IndexProximalIndex], indexTip = p[IndexTipIndex],
                middleProximal = p[MiddleProximalIndex], middleTip = p[MiddleTipIndex],
                ringProximal = p[RingProximalIndex], ringTip = p[RingTipIndex],
                littleProximal = p[LittleProximalIndex], littleTip = p[LittleTipIndex],
            };
        }
    }

    /// <summary>
    /// «Чиста» математика жестів (без MonoBehaviour і без XR) — тому її легко перевірити тестами на синтетичних позах.
    /// Ідея: палець випрямлений, якщо напрямок «основа пальця → кінчик» збігається з напрямком «зап'ястя → основа пальця»
    /// (скалярний добуток одиничних векторів ≈ 1). У зігнутого пальця кінчик загнутий назад до долоні — добуток ≤ 0.
    /// Така перевірка не залежить від розміру руки та від того, як рука повернута.
    /// </summary>
    public static class HandGestureMath
    {
        /// <summary>Відстань між кінчиками великого і вказівного, за якої щипок повний (сила = 1), м.</summary>
        public const float PinchFullDistance = 0.01f;
        /// <summary>Відстань, починаючи з якої щипка немає (сила = 0), м.</summary>
        public const float PinchNoneDistance = 0.06f;
        /// <summary>Сила щипка, з якої вважаємо жест «Pinch».</summary>
        public const float PinchGestureStrength = 0.95f;

        public const float ExtendedThreshold = 0.7f;     // палець випрямлений
        public const float CurledThreshold = 0.2f;       // палець точно не випрямлений
        public const float FistMeanThreshold = -0.2f;    // середнє для чотирьох пальців у кулаці
        public const float ThumbStraightThreshold = 0.8f;
        public const float ThumbUpThreshold = 0.6f;      // cos кута між великим пальцем і «вгору» (≈ 53°)

        /// <summary>
        /// Сила щипка 0..1 за відстанню між кінчиками великого і вказівного пальців:
        /// ≤ 1 см → 1, ≥ 6 см → 0, між ними — лінійно.
        /// </summary>
        public static float PinchStrength(Vector3 thumbTip, Vector3 indexTip)
        {
            float distance = Vector3.Distance(thumbTip, indexTip);
            return 1f - Mathf.Clamp01((distance - PinchFullDistance) / (PinchNoneDistance - PinchFullDistance));
        }

        /// <summary>
        /// «Випрямленість» пальця: cos кута між (зап'ястя → основа) і (основа → кінчик).
        /// 1 — прямий палець, 0 — зігнутий під прямим кутом, від'ємне — загнутий до долоні.
        /// </summary>
        public static float FingerExtension(Vector3 wrist, Vector3 proximal, Vector3 tip)
        {
            Vector3 palmDirection = proximal - wrist;
            Vector3 fingerDirection = tip - proximal;
            if (palmDirection.sqrMagnitude < 1e-10f || fingerDirection.sqrMagnitude < 1e-10f)
                return 0f;
            return Vector3.Dot(palmDirection.normalized, fingerDirection.normalized);
        }

        /// <summary>Розпізнає жест. up — напрямок «вгору» в тій самій системі координат, що й суглоби.</summary>
        public static HandGesture Classify(HandJointPositions j, Vector3 up)
        {
            float index = FingerExtension(j.wrist, j.indexProximal, j.indexTip);
            float middle = FingerExtension(j.wrist, j.middleProximal, j.middleTip);
            float ring = FingerExtension(j.wrist, j.ringProximal, j.ringTip);
            float little = FingerExtension(j.wrist, j.littleProximal, j.littleTip);

            // Великий палець: випрямлений, якщо фаланги лежать на одній прямій.
            Vector3 thumbBase = j.thumbProximal - j.thumbMetacarpal;
            Vector3 thumbDirection = j.thumbTip - j.thumbProximal;
            float thumbStraight = thumbBase.sqrMagnitude > 1e-10f && thumbDirection.sqrMagnitude > 1e-10f
                ? Vector3.Dot(thumbBase.normalized, thumbDirection.normalized) : 0f;
            float thumbUp = thumbDirection.sqrMagnitude > 1e-10f ? Vector3.Dot(thumbDirection.normalized, up.normalized) : 0f;

            float pinch = PinchStrength(j.thumbTip, j.indexTip);

            bool othersCurled = middle < CurledThreshold && ring < CurledThreshold && little < CurledThreshold;
            bool fourCurled = index < CurledThreshold && othersCurled;
            float fourMean = (index + middle + ring + little) / 4f;

            // Порядок перевірок важливий: від найбільш специфічного жесту до загального.
            if (fourCurled && fourMean < FistMeanThreshold && thumbStraight > ThumbStraightThreshold && thumbUp > ThumbUpThreshold)
                return HandGesture.ThumbsUp;

            if (pinch >= PinchGestureStrength)
                return HandGesture.Pinch;

            if (index > ExtendedThreshold && othersCurled)
                return HandGesture.Point;

            if (index > ExtendedThreshold && middle > ExtendedThreshold && ring > ExtendedThreshold && little > ExtendedThreshold
                && thumbStraight > ThumbStraightThreshold && pinch < 0.5f)
                return HandGesture.OpenPalm;

            if (fourCurled && fourMean < FistMeanThreshold)
                return HandGesture.Fist;

            return HandGesture.None;
        }

        /// <summary>Назва жесту українською (для табло в сцені).</summary>
        public static string DisplayName(HandGesture gesture)
        {
            switch (gesture)
            {
                case HandGesture.OpenPalm: return "Відкрита долоня";
                case HandGesture.ThumbsUp: return "Великий палець вгору";
                case HandGesture.Pinch: return "Щипок";
                case HandGesture.Point: return "Вказівний палець";
                case HandGesture.Fist: return "Кулак";
                default: return "—";
            }
        }
    }
}
