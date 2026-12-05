using System;
using System.Collections.Generic;

namespace Lab4
{
    /// <summary>Результат спроби встановити деталь у паз.</summary>
    public enum InstallResult
    {
        Installed,     // деталь встановлено
        WrongPart,     // деталь не підходить до цього паза
        SlotOccupied,  // паз уже зайнятий
        UnknownSlot,   // такого паза немає
    }

    /// <summary>
    /// Логіка збирання вузла без Unity-компонентів (чистий C#, тестується окремо).
    /// Кожен паз (slotId) приймає лише одну деталь (acceptedPartId). Рахує прогрес «зібрано N/M»
    /// і повідомляє події: деталь встановлено, знято, відхилено, вузол зібрано.
    /// </summary>
    public class AssemblyLogic
    {
        private readonly Dictionary<string, string> acceptedParts = new Dictionary<string, string>();  // паз -> яку деталь приймає
        private readonly Dictionary<string, string> installedParts = new Dictionary<string, string>(); // паз -> яка деталь стоїть

        /// <summary>Деталь встановлено: (паз, деталь).</summary>
        public event Action<string, string> PartInstalled;
        /// <summary>Деталь знято (розбирання): (паз, деталь).</summary>
        public event Action<string, string> PartRemoved;
        /// <summary>Неправильну деталь відхилено: (паз, деталь).</summary>
        public event Action<string, string> PartRejected;
        /// <summary>Усі пази заповнено — вузол зібрано.</summary>
        public event Action Completed;
        /// <summary>Прогрес змінився: (встановлено, усього).</summary>
        public event Action<int, int> ProgressChanged;

        public int TotalCount => acceptedParts.Count;
        public int InstalledCount => installedParts.Count;
        public bool IsComplete => TotalCount > 0 && InstalledCount == TotalCount;
        public int RejectedCount { get; private set; }
        public string ProgressText => "Зібрано " + InstalledCount + "/" + TotalCount;

        /// <summary>Додає паз, що приймає деталь з ідентифікатором acceptedPartId.</summary>
        public void AddSlot(string slotId, string acceptedPartId)
        {
            if (string.IsNullOrEmpty(slotId))
                throw new ArgumentException("slotId порожній");
            acceptedParts[slotId] = acceptedPartId;
        }

        public bool HasSlot(string slotId) => slotId != null && acceptedParts.ContainsKey(slotId);

        /// <summary>Чи підходить деталь до паза (без встановлення).</summary>
        public bool Accepts(string slotId, string partId)
        {
            return HasSlot(slotId) && acceptedParts[slotId] == partId;
        }

        public bool IsOccupied(string slotId) => slotId != null && installedParts.ContainsKey(slotId);

        /// <summary>Яка деталь стоїть у пазі (null — порожньо).</summary>
        public string GetInstalledPart(string slotId)
        {
            return slotId != null && installedParts.TryGetValue(slotId, out string part) ? part : null;
        }

        /// <summary>Перевіряє деталь, яку піднесли до паза: неправильна — подія PartRejected.</summary>
        public bool CheckPart(string slotId, string partId)
        {
            if (Accepts(slotId, partId))
                return true;

            RejectedCount++;
            PartRejected?.Invoke(slotId, partId);
            return false;
        }

        /// <summary>Встановлює деталь у паз.</summary>
        public InstallResult TryInstall(string slotId, string partId)
        {
            if (!HasSlot(slotId))
                return InstallResult.UnknownSlot;
            if (IsOccupied(slotId))
                return InstallResult.SlotOccupied;
            if (!CheckPart(slotId, partId))
                return InstallResult.WrongPart;

            installedParts[slotId] = partId;
            PartInstalled?.Invoke(slotId, partId);
            ProgressChanged?.Invoke(InstalledCount, TotalCount);
            if (IsComplete)
                Completed?.Invoke();
            return InstallResult.Installed;
        }

        /// <summary>Знімає деталь з паза (розбирання). false — паз і так порожній.</summary>
        public bool Remove(string slotId)
        {
            if (!IsOccupied(slotId))
                return false;

            string partId = installedParts[slotId];
            installedParts.Remove(slotId);
            PartRemoved?.Invoke(slotId, partId);
            ProgressChanged?.Invoke(InstalledCount, TotalCount);
            return true;
        }
    }
}
