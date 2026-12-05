using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace Lab6
{
    /// <summary>
    /// Автоматична перевірка мультиплеєра без шолома (аргумент -autotest).
    /// Запускаються дві копії збірки: "-host -autotest" і "-client 127.0.0.1 -autotest".
    /// - Обидві копії «рухають головою й руками»: позиції камери й контролерів змінюються за синусоїдою
    ///   (замість шолома), а мережевий аватар це повторює.
    /// - Клієнт через 4 с після під'єднання бере деталь Gear (як рука з Grip), 8 с водить її по колу над верстаком і відпускає.
    /// - Щосекунди кожна копія пише в лог рядки [Lab6]: скільки гравців, де голова/руки чужого аватара,
    ///   хто власник деталі і де вона. У кінці — рядок "AUTOTEST RESULT ... PASS/FAIL" і вихід з кодом 0/1.
    /// </summary>
    public class Lab6AutoTest : MonoBehaviour
    {
        public string detailName = "Gear";

        private const float GrabAt = 4f;      // с після під'єднання
        private const float ReleaseAt = 12f;

        private NetworkManager network;
        private Lab6LaunchArgs args;
        private bool isHostRole;

        // Що побачили (для підсумку).
        private int maxConnected;
        private readonly Dictionary<ulong, Vector3> firstRemoteHead = new Dictionary<ulong, Vector3>();
        private readonly Dictionary<ulong, float> firstSeen = new Dictionary<ulong, float>();
        private float maxRemoteHeadShift;
        private int remoteSamples;
        private bool sawDetailOwnedByClient;
        private float maxDetailShiftWhileClientOwned;
        private bool iBecameOwner;
        private Vector3 detailStart;

        // Клієнтська «рука» для захоплення.
        private XRDirectInteractor testHand;
        private NetworkGrabbable detail;
        private bool grabbed, released, grabFailLogged;

        private void Start()
        {
            NetworkSessionManager session = NetworkSessionManager.Instance;
            args = session != null ? session.LaunchArgs : new Lab6LaunchArgs();
            if (!args.AutoTest)
            {
                enabled = false;
                return;
            }

            network = NetworkManager.Singleton;
            isHostRole = args.Mode == NetworkMode.Host || args.Mode == NetworkMode.Server;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None); // лог без стеків — легше читати
            Application.targetFrameRate = 60; // як у звичайній грі (у -nographics кадрів інакше тисячі за секунду)

            // Шолома немає: вимикаємо Tracked Pose Driver, щоб самим задавати позиції голови й контролерів.
            if (LocalXRRig.Instance != null)
            {
                foreach (TrackedPoseDriver driver in LocalXRRig.Instance.GetComponentsInChildren<TrackedPoseDriver>(true))
                    driver.enabled = false;
            }

            // Деталь шукаємо після під'єднання (FindDetail): у клієнта мережеві об'єкти сцени активуються лише після синхронізації.

            Lab6Log.Info("AUTOTEST start role=" + args.Mode + " duration=" + args.AutoTestSeconds.ToString(CultureInfo.InvariantCulture) + "s");
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            float start = Time.realtimeSinceStartup;
            while (!(network.IsServer || network.IsConnectedClient))
            {
                if (Time.realtimeSinceStartup - start > 25f)
                {
                    Finish(false, "no connection in 25 s");
                    yield break;
                }
                yield return null;
            }

            float connectedAt = Time.realtimeSinceStartup;
            Lab6Log.Info("AUTOTEST connected localClientId=" + network.LocalClientId);
            FindDetail();
            float nextReport = 0f;

            while (Time.realtimeSinceStartup - start < args.AutoTestSeconds)
            {
                if (!(network.IsServer || network.IsConnectedClient))
                {
                    Lab6Log.Info("AUTOTEST connection lost");
                    break;
                }

                float t = Time.realtimeSinceStartup - connectedAt;
                AnimateRig(t);
                if (!isHostRole)
                    ClientGrabScenario(t);
                Observe();

                if (Time.realtimeSinceStartup >= nextReport)
                {
                    Report(t);
                    nextReport = Time.realtimeSinceStartup + 1f;
                }
                yield return null;
            }

            Finish(Evaluate(out string details), details);
        }

        private void FindDetail()
        {
            foreach (NetworkGrabbable candidate in FindObjectsByType<NetworkGrabbable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.name == detailName)
                    detail = candidate;
            }
            if (detail != null)
                detailStart = detail.transform.position;
            Lab6Log.Info("AUTOTEST detail " + detailName + (detail != null ? " found, active=" + detail.gameObject.activeInHierarchy + " spawned=" + detail.IsSpawned : " NOT FOUND"));
        }

        /// <summary>«Рух шолома»: голова ходить по колу, руки погойдуються. У хоста амплітуда менша.</summary>
        private void AnimateRig(float t)
        {
            LocalXRRig rig = LocalXRRig.Instance;
            if (rig == null)
                return;

            Vector3 origin = rig.transform.position;
            float radius = isHostRole ? 0.2f : 0.5f;
            rig.head.position = origin + new Vector3(Mathf.Sin(t) * radius, 1.6f, Mathf.Cos(t) * radius);
            rig.head.rotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.5f) * 40f, 0f);
            rig.leftHand.position = origin + new Vector3(-0.3f, 1.1f + Mathf.Sin(t * 2f) * 0.2f, 0.4f);

            if (isHostRole || released || t < GrabAt - 1.5f)
                rig.rightHand.position = origin + new Vector3(0.3f, 1.1f + Mathf.Cos(t * 2f) * 0.2f, 0.4f);
        }

        /// <summary>Клієнт: взяти деталь, поводити її і відпустити.</summary>
        private void ClientGrabScenario(float t)
        {
            LocalXRRig rig = LocalXRRig.Instance;
            if (rig == null || detail == null)
                return;

            // За 1,5 с до захоплення підводимо руку до деталі: XRDirectInteractor має «відчути» її своїм тригером
            // (фізика повідомляє про дотик лише в наступних кадрах), інакше CanSelect поверне false.
            if (!grabbed && t > GrabAt - 1.5f)
            {
                if (testHand == null)
                    testHand = CreateTestHand(rig.rightHand);
                rig.rightHand.position = detail.transform.position;
            }

            if (!grabbed && t >= GrabAt)
            {
                detailStart = detail.transform.position;
                testHand.selectInput.manualPerformed = true;       // «натиснули Grip»
                var grab = detail.GetComponent<XRGrabInteractable>();
                if (!grab.isSelected)
                    grab.interactionManager.SelectEnter((IXRSelectInteractor)testHand, (IXRSelectInteractable)grab);
                grabbed = grab.isSelected;                         // якщо не вийшло — повторимо в наступному кадрі
                if (grabbed)
                    Lab6Log.Info("AUTOTEST client grabbed " + detail.name + " at " + Lab6Log.V(detailStart));
                else if (t > GrabAt + 2f && !grabFailLogged)
                {
                    grabFailLogged = true;
                    Lab6Log.Warn("AUTOTEST grab is not possible yet (no select)");
                }
            }

            if (grabbed && !released)
            {
                // Піднімаємо деталь на 0,4 м і водимо по колу (~0,5 м) над верстаком.
                // Останню секунду рука нерухома над верстаком — деталь кладуть, а не кидають.
                float phase = (Mathf.Min(t, ReleaseAt - 1f) - GrabAt) * 1.2f;
                rig.rightHand.position = detailStart + new Vector3(0.5f - Mathf.Cos(phase) * 0.5f, 0.4f, Mathf.Sin(phase) * 0.4f);

                if (t >= ReleaseAt)
                {
                    released = true;
                    testHand.selectInput.manualPerformed = false;  // «відпустили Grip»
                    var grab = detail.GetComponent<XRGrabInteractable>();
                    if (grab.isSelected)
                        grab.interactionManager.SelectExit((IXRSelectInteractor)testHand, (IXRSelectInteractable)grab);
                    Lab6Log.Info("AUTOTEST client released " + detail.name + " at " + Lab6Log.V(detail.transform.position));
                }
            }

            // Тестова рука повторює правий контролер.
            if (testHand != null)
                testHand.transform.SetPositionAndRotation(rig.rightHand.position, rig.rightHand.rotation);
        }

        /// <summary>Невидима «рука» (XRDirectInteractor), кнопку Grip якої натискаємо з коду (ManualValue).</summary>
        private static XRDirectInteractor CreateTestHand(Transform follow)
        {
            var go = new GameObject("AutoTest Hand");
            // Не дитина Right Controller: XRInputModalityManager вимикає контролери, коли їх не відстежує шолом.
            go.transform.position = follow.position;
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.05f;
            go.AddComponent<Rigidbody>().isKinematic = true; // щоб тригер працював і з кінематичними деталями
            var hand = go.AddComponent<XRDirectInteractor>();
            hand.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
            hand.selectInput.manualPerformed = false;
            return hand;
        }

        /// <summary>Щокадру збираємо статистику: чужі аватари і власник деталі.</summary>
        private void Observe()
        {
            if (network.IsServer)
                maxConnected = Mathf.Max(maxConnected, network.ConnectedClientsIds.Count);
            else
                maxConnected = Mathf.Max(maxConnected, PlayerAvatar.All.Count);

            foreach (PlayerAvatar avatar in PlayerAvatar.All)
            {
                if (avatar.IsOwner)
                    continue;
                // Перші 2 с після появи аватара не рахуємо: гравець ще переноситься в свою точку появи.
                if (!firstSeen.TryGetValue(avatar.OwnerClientId, out float seenAt))
                    firstSeen[avatar.OwnerClientId] = seenAt = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - seenAt < 2f)
                    continue;
                if (!firstRemoteHead.TryGetValue(avatar.OwnerClientId, out Vector3 first))
                {
                    firstRemoteHead[avatar.OwnerClientId] = avatar.head.position;
                    continue;
                }
                maxRemoteHeadShift = Mathf.Max(maxRemoteHeadShift, Vector3.Distance(first, avatar.head.position));
            }

            if (detail != null && detail.IsSpawned)
            {
                if (detail.OwnerClientId != NetworkManager.ServerClientId)
                {
                    sawDetailOwnedByClient = true;
                    maxDetailShiftWhileClientOwned = Mathf.Max(maxDetailShiftWhileClientOwned,
                        Vector3.Distance(detailStart, detail.transform.position));
                }
                if (detail.IsOwner && !network.IsServer)
                    iBecameOwner = true;
            }
        }

        private void Report(float t)
        {
            string role = network.IsHost ? "host" : network.IsServer ? "server" : "client";
            int clients = network.IsServer ? network.ConnectedClientsIds.Count : PlayerAvatar.All.Count;
            Lab6Log.Info(string.Format(CultureInfo.InvariantCulture, "AUTOTEST t={0:F0} role={1} clients={2}", t, role, clients));

            foreach (PlayerAvatar avatar in PlayerAvatar.All)
            {
                if (avatar.IsOwner)
                    continue;
                remoteSamples++;
                Lab6Log.Info("  remote avatar owner=" + avatar.OwnerClientId + " name='" + avatar.PlayerName.Value +
                             "' head=" + Lab6Log.V(avatar.head.position) + " left=" + Lab6Log.V(avatar.leftHand.position) +
                             " right=" + Lab6Log.V(avatar.rightHand.position));
            }

            if (detail != null && detail.IsSpawned)
            {
                ulong holder = detail.HolderClientId.Value;
                Lab6Log.Info("  detail " + detail.name + " owner=" + detail.OwnerClientId +
                             " holder=" + (holder == Lab6Rules.NoHolder ? "nobody" : holder.ToString()) +
                             " pos=" + Lab6Log.V(detail.transform.position));
            }
        }

        private bool Evaluate(out string details)
        {
            bool twoPlayers = maxConnected >= 2;
            bool remoteMoved = maxRemoteHeadShift > 0.1f;
            bool ok;
            if (isHostRole)
            {
                // Хост мав побачити: 2 гравці, рух голови клієнта, деталь перейшла клієнту і рухалась.
                bool detailSynced = sawDetailOwnedByClient && maxDetailShiftWhileClientOwned > 0.2f;
                ok = twoPlayers && remoteMoved && detailSynced;
                details = string.Format(CultureInfo.InvariantCulture,
                    "players={0} remoteHeadShift={1:F2}m remoteSamples={2} detailOwnedByClient={3} detailShift={4:F2}m",
                    maxConnected, maxRemoteHeadShift, remoteSamples, sawDetailOwnedByClient, maxDetailShiftWhileClientOwned);
            }
            else
            {
                // Клієнт мав побачити: аватар хоста рухається, сам став власником деталі.
                ok = twoPlayers && remoteMoved && iBecameOwner && grabbed && released;
                details = string.Format(CultureInfo.InvariantCulture,
                    "players={0} remoteHeadShift={1:F2}m remoteSamples={2} becameOwner={3} grabbed={4} released={5}",
                    maxConnected, maxRemoteHeadShift, remoteSamples, iBecameOwner, grabbed, released);
            }
            return ok;
        }

        private void Finish(bool ok, string details)
        {
            Lab6Log.Info("AUTOTEST RESULT role=" + args.Mode + " " + (ok ? "PASS" : "FAIL") + " " + details);
            if (network != null && (network.IsServer || network.IsClient))
                network.Shutdown();
            StartCoroutine(Quit(ok ? 0 : 1));
        }

        private static IEnumerator Quit(int code)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(code);
        }
    }
}
