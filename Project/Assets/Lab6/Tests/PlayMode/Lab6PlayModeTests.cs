using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace Lab6.Tests
{
    /// <summary>
    /// PlayMode-тести сцени Lab6_Multiplayer:
    /// 1) у сцені є все потрібне для мультиплеєра (NetworkManager + UnityTransport, аватар, мережеві деталі);
    /// 2) «живий» запуск хоста в тесті: з'являється аватар, деталі спавняться, захоплення змінює HolderClientId.
    /// Двоклієнтську синхронізацію перевіряє окремий автотест двох копій збірки (див. lab6/NOTES.md).
    /// </summary>
    public class Lab6PlayModeTests
    {
        private const string SceneName = "Lab6_Multiplayer";
        private Scene scene;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
            yield return null;
            scene = SceneManager.GetSceneByName(SceneName);
            Assert.IsTrue(scene.isLoaded, "Сцена Lab6_Multiplayer має бути в Build Settings");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null)
            {
                manager.Shutdown();
                yield return null;
                Object.Destroy(manager.gameObject); // NetworkManager переноситься в DontDestroyOnLoad — прибираємо вручну
            }
            if (scene.IsValid() && scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        private T[] FindAllInScene<T>() where T : Component
        {
            var result = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<T>(true));
            // NetworkManager уже міг переїхати в DontDestroyOnLoad.
            if (typeof(T) == typeof(NetworkManager) && result.Count == 0 && NetworkManager.Singleton != null)
                result.Add(NetworkManager.Singleton.GetComponent<T>());
            return result.ToArray();
        }

        [Test]
        public void Scene_HasNetworkManagerTransportAvatarAndSharedDetails()
        {
            NetworkManager[] managers = FindAllInScene<NetworkManager>();
            Assert.AreEqual(1, managers.Length, "Має бути рівно один NetworkManager");
            NetworkManager manager = managers[0];

            var transport = manager.GetComponent<UnityTransport>();
            Assert.IsNotNull(transport, "Потрібен UnityTransport");
            Assert.AreSame(transport, manager.NetworkConfig.NetworkTransport, "UnityTransport має бути вибраний у NetworkConfig");
            Assert.IsNotNull(manager.GetComponent<NetworkSessionManager>());
            Assert.IsTrue(manager.NetworkConfig.ConnectionApproval, "Перевірка кімнати працює через Connection Approval");

            // Аватар — Player Prefab, зареєстрований у списку мережевих префабів.
            GameObject playerPrefab = manager.NetworkConfig.PlayerPrefab;
            Assert.IsNotNull(playerPrefab, "Player Prefab не задано");
            Assert.IsNotNull(playerPrefab.GetComponent<NetworkObject>());
            var avatar = playerPrefab.GetComponent<PlayerAvatar>();
            Assert.IsNotNull(avatar);
            Assert.IsNotNull(avatar.head); Assert.IsNotNull(avatar.leftHand); Assert.IsNotNull(avatar.rightHand);
            foreach (Transform part in new[] { avatar.head, avatar.leftHand, avatar.rightHand })
            {
                var nt = part.GetComponent<NetworkTransform>();
                Assert.IsNotNull(nt, part.name + " без NetworkTransform");
                Assert.AreEqual(NetworkTransform.AuthorityModes.Owner, nt.AuthorityMode, part.name + " має керуватися власником");
            }
            bool registered = false;
            foreach (NetworkPrefabsList list in manager.NetworkConfig.Prefabs.NetworkPrefabsLists)
                registered |= list != null && list.Contains(playerPrefab);
            Assert.IsTrue(registered, "Аватар має бути в NetworkPrefabsList");

            // Спільні деталі: XRGrabInteractable + NetworkObject + NetworkTransform(Owner) + NetworkGrabbable.
            NetworkGrabbable[] details = FindAllInScene<NetworkGrabbable>();
            Assert.GreaterOrEqual(details.Length, 2, "Потрібно щонайменше 2 мережеві деталі");
            var hashes = new HashSet<uint>();
            foreach (NetworkGrabbable detail in details)
            {
                Assert.IsNotNull(detail.GetComponent<XRGrabInteractable>());
                var netObj = detail.GetComponent<NetworkObject>();
                Assert.IsNotNull(netObj);
                Assert.IsTrue(netObj.DontDestroyWithOwner, detail.name + ": деталь не має зникати, коли власник виходить");
                Assert.AreEqual(NetworkTransform.AuthorityModes.Owner, detail.GetComponent<NetworkTransform>().AuthorityMode);
                Assert.AreNotEqual(0u, netObj.PrefabIdHash, detail.name + ": GlobalObjectIdHash не згенеровано");
                Assert.IsTrue(hashes.Add(netObj.PrefabIdHash), detail.name + ": хеш не унікальний");
            }

            Assert.AreEqual(1, FindAllInScene<SessionInfo>().Length, "SessionInfo (назва кімнати) має бути в сцені");
            Assert.AreEqual(1, FindAllInScene<LobbyUI>().Length, "Панель лобі");
            Assert.AreEqual(1, FindAllInScene<LocalXRRig>().Length, "LocalXRRig на XR Origin");
            Assert.AreEqual(RenderMode.WorldSpace, FindAllInScene<LobbyUI>()[0].GetComponent<Canvas>().renderMode);
        }

        [UnityTest]
        public IEnumerator Host_SpawnsAvatarAndDetails_GrabSetsHolder()
        {
            NetworkManager manager = FindAllInScene<NetworkManager>()[0];
            var session = manager.GetComponent<NetworkSessionManager>();
            session.port = 7795; // окремий порт, щоб не заважати запущеним копіям гри
            session.roomName = "Тест";
            session.playerName = "Тестер";

            Assert.IsTrue(session.StartHost(), "Хост не стартував");
            yield return null;
            yield return null;

            Assert.IsTrue(manager.IsHost);
            Assert.AreEqual(1, PlayerAvatar.All.Count, "Має з'явитися аватар хоста");
            Assert.AreEqual("Тестер", PlayerAvatar.All[0].PlayerName.Value.ToString());
            Assert.AreEqual("Тест", SessionInfo.Instance.RoomName.Value.ToString());

            NetworkGrabbable gear = null;
            foreach (NetworkGrabbable detail in FindAllInScene<NetworkGrabbable>())
            {
                Assert.IsTrue(detail.IsSpawned, detail.name + " не заспавнено сервером");
                if (detail.name == "Gear") gear = detail;
            }
            Assert.IsNotNull(gear);
            Assert.AreEqual(Lab6Rules.NoHolder, gear.HolderClientId.Value);

            // «Рука» хоста бере деталь → сервер записує, хто тримає.
            var hand = new GameObject("TestHand");
            hand.transform.position = gear.transform.position;
            var interactor = hand.AddComponent<XRDirectInteractor>();
            yield return null;
            var grab = gear.GetComponent<XRGrabInteractable>();
            grab.interactionManager.SelectEnter((IXRSelectInteractor)interactor, (IXRSelectInteractable)grab);
            yield return null;
            Assert.AreEqual(0ul, gear.HolderClientId.Value, "Хост (clientId 0) має тримати деталь");
            Assert.IsTrue(gear.IsOwner);

            grab.interactionManager.SelectExit((IXRSelectInteractor)interactor, (IXRSelectInteractable)grab);
            yield return null;
            Assert.AreEqual(Lab6Rules.NoHolder, gear.HolderClientId.Value, "Після відпускання деталь вільна");
            Assert.IsFalse(gear.GetComponent<Rigidbody>().isKinematic, "У власника фізика працює");
            Object.Destroy(hand);
        }
    }
}
