using NUnit.Framework;
using UnityEngine;

namespace Lab6.Tests
{
    /// <summary>
    /// Юніт-тести «чистої» логіки лаби 6 (без мережі й сцени): розбір аргументів командного рядка,
    /// кольори аватарів, правила володіння деталлю, дані під'єднання та перевірка кімнати.
    /// </summary>
    public class Lab6LogicTests
    {
        // ---------- Аргументи командного рядка ----------

        [Test]
        public void Args_Empty_DefaultsToManualLobby()
        {
            Lab6LaunchArgs args = Lab6LaunchArgs.Parse(new[] { "Lab6.exe" });
            Assert.AreEqual(NetworkMode.None, args.Mode);
            Assert.AreEqual("127.0.0.1", args.Address);
            Assert.AreEqual(7777, args.Port);
            Assert.IsFalse(args.AutoTest);
        }

        [Test]
        public void Args_HostWithPortAndAutotest()
        {
            Lab6LaunchArgs args = Lab6LaunchArgs.Parse(new[] { "Lab6.exe", "-batchmode", "-host", "-port", "7801", "-autotest", "-duration", "12.5" });
            Assert.AreEqual(NetworkMode.Host, args.Mode);
            Assert.AreEqual(7801, args.Port);
            Assert.IsTrue(args.AutoTest);
            Assert.AreEqual(12.5f, args.AutoTestSeconds, 1e-4f);
        }

        [Test]
        public void Args_ClientWithAddressRoomAndName()
        {
            Lab6LaunchArgs args = Lab6LaunchArgs.Parse(new[] { "-client", "192.168.0.10", "-room", "Цех-2", "-name", "Влад" });
            Assert.AreEqual(NetworkMode.Client, args.Mode);
            Assert.AreEqual("192.168.0.10", args.Address);
            Assert.AreEqual("Цех-2", args.Room);
            Assert.AreEqual("Влад", args.PlayerName);
        }

        [Test]
        public void Args_ClientWithoutAddress_UsesLocalhost_AndBadPortIgnored()
        {
            Lab6LaunchArgs args = Lab6LaunchArgs.Parse(new[] { "-client", "-port", "abc", "-server" });
            Assert.AreEqual(NetworkMode.Server, args.Mode, "Останній режим перемагає");
            Assert.AreEqual("127.0.0.1", args.Address);
            Assert.AreEqual(7777, args.Port, "Некоректний порт не змінює значення за замовчуванням");
        }

        [Test]
        public void Args_Null_IsSafe()
        {
            Assert.AreEqual(NetworkMode.None, Lab6LaunchArgs.Parse(null).Mode);
        }

        // ---------- Кольори і точки появи ----------

        [Test]
        public void AvatarColor_DifferentForFirstPlayers_AndRepeatsCyclically()
        {
            Assert.AreNotEqual(Lab6Rules.AvatarColor(0), Lab6Rules.AvatarColor(1));
            Assert.AreNotEqual(Lab6Rules.AvatarColor(1), Lab6Rules.AvatarColor(2));
            int n = Lab6Rules.AvatarPalette.Length;
            Assert.AreEqual(Lab6Rules.AvatarColor(3), Lab6Rules.AvatarColor((ulong)(3 + n)));
        }

        [Test]
        public void SpawnPosition_PlayersDoNotOverlap()
        {
            for (ulong a = 0; a < 4; a++)
                for (ulong b = a + 1; b < 4; b++)
                    Assert.Greater(Vector3.Distance(Lab6Rules.SpawnPosition(a), Lab6Rules.SpawnPosition(b)), 1f);
        }

        [Test]
        public void DefaultName_HostAndClient()
        {
            Assert.AreEqual("Хост", Lab6Rules.DefaultPlayerName(0));
            Assert.AreEqual("Гравець 3", Lab6Rules.DefaultPlayerName(3));
        }

        // ---------- Правила володіння деталлю ----------

        [Test]
        public void Ownership_FreeDetail_AnyoneCanTake()
        {
            Assert.IsTrue(Lab6Rules.CanTakeOwnership(Lab6Rules.NoHolder, 0));
            Assert.IsTrue(Lab6Rules.CanTakeOwnership(Lab6Rules.NoHolder, 5));
        }

        [Test]
        public void Ownership_HeldByOther_IsDenied_HeldBySelf_IsAllowed()
        {
            Assert.IsFalse(Lab6Rules.CanTakeOwnership(1, 2), "Не можна забрати деталь з чужої руки");
            Assert.IsTrue(Lab6Rules.CanTakeOwnership(2, 2), "Повторний запит того, хто тримає, — дозволено");
        }

        [Test]
        public void Release_OnlyByHolder()
        {
            Assert.IsTrue(Lab6Rules.CanRelease(1, 1));
            Assert.IsFalse(Lab6Rules.CanRelease(1, 0));
            Assert.IsFalse(Lab6Rules.CanRelease(Lab6Rules.NoHolder, 0));
        }

        // ---------- Під'єднання до кімнати ----------

        [Test]
        public void Payload_RoundTrip_WithCyrillicAndSeparatorInName()
        {
            byte[] data = Lab6Rules.EncodePayload("Цех-1", "Влад|ІМ-31");
            Lab6Rules.DecodePayload(data, out string room, out string playerName);
            Assert.AreEqual("Цех-1", room);
            Assert.AreEqual("Влад|ІМ-31", playerName);
        }

        [Test]
        public void Payload_EmptyOrNull()
        {
            Lab6Rules.DecodePayload(null, out string room, out string playerName);
            Assert.AreEqual("", room);
            Assert.AreEqual("", playerName);
        }

        [Test]
        public void Approval_SameRoom_IgnoringCaseAndSpaces()
        {
            Assert.IsTrue(Lab6Rules.ApproveConnection("Цех-1", " цех-1 ", 1, out string reason));
            Assert.AreEqual("", reason);
        }

        [Test]
        public void Approval_WrongRoomOrFull_IsRejectedWithReason()
        {
            Assert.IsFalse(Lab6Rules.ApproveConnection("Цех-1", "Цех-2", 1, out string reason1));
            StringAssert.Contains("кімната", reason1.ToLowerInvariant());
            Assert.IsFalse(Lab6Rules.ApproveConnection("Цех-1", "Цех-1", Lab6Rules.MaxPlayers, out string reason2));
            StringAssert.Contains("заповнена", reason2);
        }

        [Test]
        public void ClampName_FitsIntoFixedString()
        {
            string longName = new string('Ж', 40); // 80 байтів UTF-8
            string clamped = Lab6Rules.ClampName(longName);
            Assert.LessOrEqual(System.Text.Encoding.UTF8.GetByteCount(clamped), 29);
            Assert.AreEqual("Влад", Lab6Rules.ClampName("  Влад "));
        }
    }
}
