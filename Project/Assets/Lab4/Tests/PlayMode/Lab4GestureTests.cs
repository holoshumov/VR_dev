using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Lab4.Tests
{
    /// <summary>
    /// Тести математики жестів на синтетичних позах рук (без шолома і без XR).
    /// Рука в тестах: зап'ястя в (0,0,0), пальці спрямовані вперед (+Z), долоня донизу.
    /// Окремий тест проганяє записані пози з XR Interaction Simulator (ті самі, якими симулятор «грає» руками).
    /// </summary>
    public class Lab4GestureTests
    {
        private static readonly float[] FingerX = { -0.03f, -0.01f, 0.01f, 0.03f }; // вказівний, середній, безіменний, мізинець

        private enum Thumb { Side, Up, Down, Curled }

        /// <summary>Будує синтетичну позу: які з 4 пальців випрямлені і де великий палець.</summary>
        private static HandJointPositions MakeHand(bool index, bool middle, bool ring, bool little, Thumb thumb)
        {
            bool[] extended = { index, middle, ring, little };
            var proximal = new Vector3[4];
            var tips = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                proximal[i] = new Vector3(FingerX[i], 0f, 0.09f);
                // Випрямлений — кінчик далі вперед; зігнутий — кінчик загнутий вниз і назад до долоні.
                tips[i] = extended[i] ? new Vector3(FingerX[i], 0f, 0.17f) : new Vector3(FingerX[i], -0.03f, 0.06f);
            }

            var j = new HandJointPositions
            {
                wrist = Vector3.zero,
                indexProximal = proximal[0], indexTip = tips[0],
                middleProximal = proximal[1], middleTip = tips[1],
                ringProximal = proximal[2], ringTip = tips[2],
                littleProximal = proximal[3], littleTip = tips[3],
            };

            switch (thumb)
            {
                case Thumb.Side:   // відведений убік і прямий
                    j.thumbMetacarpal = new Vector3(-0.03f, 0f, 0.02f);
                    j.thumbProximal = new Vector3(-0.05f, 0f, 0.05f);
                    j.thumbTip = new Vector3(-0.08f, 0f, 0.09f);
                    break;
                case Thumb.Up:     // прямий, дивиться вгору
                    j.thumbMetacarpal = new Vector3(-0.03f, -0.02f, 0.03f);
                    j.thumbProximal = new Vector3(-0.04f, 0.01f, 0.04f);
                    j.thumbTip = new Vector3(-0.045f, 0.06f, 0.045f);
                    break;
                case Thumb.Down:   // прямий, дивиться вниз («палець вниз»)
                    j.thumbMetacarpal = new Vector3(-0.03f, 0.02f, 0.03f);
                    j.thumbProximal = new Vector3(-0.04f, -0.01f, 0.04f);
                    j.thumbTip = new Vector3(-0.045f, -0.06f, 0.045f);
                    break;
                default:           // загнутий поперек долоні
                    j.thumbMetacarpal = new Vector3(-0.03f, 0f, 0.02f);
                    j.thumbProximal = new Vector3(-0.04f, -0.01f, 0.05f);
                    j.thumbTip = new Vector3(-0.01f, -0.03f, 0.07f);
                    break;
            }
            return j;
        }

        // ---------- Сила щипка ----------

        [Test]
        public void PinchStrength_TouchingTips_IsOne()
        {
            Assert.AreEqual(1f, HandGestureMath.PinchStrength(Vector3.zero, new Vector3(0.005f, 0f, 0f)), 1e-4f);
        }

        [Test]
        public void PinchStrength_FarTips_IsZero()
        {
            Assert.AreEqual(0f, HandGestureMath.PinchStrength(Vector3.zero, new Vector3(0.1f, 0f, 0f)), 1e-4f);
        }

        [Test]
        public void PinchStrength_Midway_IsLinear()
        {
            // 3.5 см — посередині між 1 см (1.0) і 6 см (0.0).
            Assert.AreEqual(0.5f, HandGestureMath.PinchStrength(Vector3.zero, new Vector3(0f, 0.035f, 0f)), 1e-3f);
        }

        [Test]
        public void FingerExtension_StraightIsOne_CurledIsNegative()
        {
            Assert.AreEqual(1f, HandGestureMath.FingerExtension(Vector3.zero, new Vector3(0, 0, 0.09f), new Vector3(0, 0, 0.17f)), 1e-4f);
            Assert.Less(HandGestureMath.FingerExtension(Vector3.zero, new Vector3(0, 0, 0.09f), new Vector3(0, -0.03f, 0.06f)), 0f);
        }

        // ---------- Розпізнавання жестів ----------

        [Test]
        public void Classify_OpenPalm()
        {
            Assert.AreEqual(HandGesture.OpenPalm, HandGestureMath.Classify(MakeHand(true, true, true, true, Thumb.Side), Vector3.up));
        }

        [Test]
        public void Classify_ThumbsUp()
        {
            Assert.AreEqual(HandGesture.ThumbsUp, HandGestureMath.Classify(MakeHand(false, false, false, false, Thumb.Up), Vector3.up));
        }

        [Test]
        public void Classify_ThumbsDown_IsNotThumbsUp()
        {
            HandGesture g = HandGestureMath.Classify(MakeHand(false, false, false, false, Thumb.Down), Vector3.up);
            Assert.AreNotEqual(HandGesture.ThumbsUp, g);
            Assert.AreEqual(HandGesture.Fist, g);
        }

        [Test]
        public void Classify_Fist()
        {
            Assert.AreEqual(HandGesture.Fist, HandGestureMath.Classify(MakeHand(false, false, false, false, Thumb.Curled), Vector3.up));
        }

        [Test]
        public void Classify_Point()
        {
            Assert.AreEqual(HandGesture.Point, HandGestureMath.Classify(MakeHand(true, false, false, false, Thumb.Curled), Vector3.up));
        }

        [Test]
        public void Classify_Pinch()
        {
            HandJointPositions j = MakeHand(false, true, true, true, Thumb.Side);
            j.indexTip = j.thumbTip + new Vector3(0.004f, 0f, 0f); // кінчики торкаються
            Assert.AreEqual(HandGesture.Pinch, HandGestureMath.Classify(j, Vector3.up));
        }

        [Test]
        public void FromJointArray_UsesXRHandJointOrder()
        {
            var p = new Vector3[HandJointPositions.JointCount];
            for (int i = 0; i < p.Length; i++)
                p[i] = new Vector3(i, 0f, 0f);
            HandJointPositions j = HandJointPositions.FromJointArray(p);
            // Індекс = XRHandJointID - 1 (Wrist = 1 у XRHandJointID).
            Assert.AreEqual((int)UnityEngine.XR.Hands.XRHandJointID.IndexTip - 1, (int)j.indexTip.x);
            Assert.AreEqual((int)UnityEngine.XR.Hands.XRHandJointID.ThumbTip - 1, (int)j.thumbTip.x);
            Assert.AreEqual((int)UnityEngine.XR.Hands.XRHandJointID.LittleProximal - 1, (int)j.littleProximal.x);
        }

        // ---------- HandGestureReader ----------

        [Test]
        public void Reader_ApplyJoints_UpdatesGestureAndRaisesEventOnce()
        {
            var go = new GameObject("TestReader");
            try
            {
                var reader = go.AddComponent<HandGestureReader>();
                var events = new List<HandGesture>();
                reader.GestureChanged += g => events.Add(g);

                HandJointPositions thumbsUp = MakeHand(false, false, false, false, Thumb.Up);
                reader.ApplyJoints(thumbsUp, Vector3.up);
                reader.ApplyJoints(thumbsUp, Vector3.up); // той самий жест — повторної події немає

                Assert.IsTrue(reader.IsTracked);
                Assert.AreEqual(HandGesture.ThumbsUp, reader.CurrentGesture);
                CollectionAssert.AreEqual(new[] { HandGesture.ThumbsUp }, events);

                reader.ApplyJoints(MakeHand(true, true, true, true, Thumb.Side), Vector3.up);
                Assert.AreEqual(HandGesture.OpenPalm, reader.CurrentGesture);
                Assert.AreEqual(2, events.Count);
                Assert.AreEqual(0f, reader.PinchStrength, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GestureDisplay_ThumbsUp_ShowsOkSign()
        {
            var board = new GameObject("TestBoard");
            var readerGo = new GameObject("TestReaderRight");
            try
            {
                var reader = readerGo.AddComponent<HandGestureReader>();
                var ok = new GameObject("Ok");
                ok.transform.SetParent(board.transform);
                board.SetActive(false);
                var display = board.AddComponent<GestureDisplay>();
                display.rightHand = reader;
                display.okSign = ok;
                board.SetActive(true); // Awake + OnEnable (підписка на подію)

                Assert.IsFalse(ok.activeSelf);
                reader.ApplyJoints(MakeHand(false, false, false, false, Thumb.Up), Vector3.up);
                Assert.IsTrue(ok.activeSelf, "Знак OK має з'явитися на жест «великий палець вгору».");
                Assert.AreEqual(1, display.ThumbsUpCount);
            }
            finally
            {
                Object.DestroyImmediate(board);
                Object.DestroyImmediate(readerGo);
            }
        }

#if UNITY_EDITOR
        // ---------- Записані пози XR Interaction Simulator ----------

        private const string CapturesFolder = "Assets/Samples/XR Interaction Toolkit/3.3.2/XR Interaction Simulator/Hand Expressions/";

        /// <summary>Читає 26 позицій суглобів з ассета HandExpressionCapture (клас internal, тому через SerializedObject).</summary>
        private static HandJointPositions LoadCapture(string fileName, bool left)
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(CapturesFolder + fileName);
            Assert.IsNotNull(asset, "Немає запису пози " + fileName);
            UnityEditor.SerializedProperty poses = new UnityEditor.SerializedObject(asset)
                .FindProperty(left ? "m_LeftCapturedPoses" : "m_RightCapturedPoses");
            Assert.AreEqual(HandJointPositions.JointCount, poses.arraySize);
            var p = new Vector3[poses.arraySize];
            for (int i = 0; i < p.Length; i++)
                p[i] = poses.GetArrayElementAtIndex(i).FindPropertyRelative("position").vector3Value;
            return HandJointPositions.FromJointArray(p);
        }

        [TestCase("Open Expression Capture.asset", HandGesture.OpenPalm)]
        [TestCase("Thumb Expression Capture.asset", HandGesture.ThumbsUp)]
        [TestCase("Poke Expression Capture.asset", HandGesture.Point)]
        [TestCase("Pinch Expression Capture.asset", HandGesture.Pinch)]
        [TestCase("Fist Expression Capture.asset", HandGesture.Fist)]
        [TestCase("Grab Expression Capture.asset", HandGesture.None)]
        public void Classify_SimulatorCaptures_BothHands(string file, HandGesture expected)
        {
            Assert.AreEqual(expected, HandGestureMath.Classify(LoadCapture(file, true), Vector3.up), "Ліва рука: " + file);
            Assert.AreEqual(expected, HandGestureMath.Classify(LoadCapture(file, false), Vector3.up), "Права рука: " + file);
        }
#endif
    }
}
