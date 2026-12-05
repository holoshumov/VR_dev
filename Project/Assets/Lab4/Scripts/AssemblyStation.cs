using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab4
{
    /// <summary>
    /// Монтажна станція (вузол «вал + підшипник + шестерня»): збирає пази в AssemblyLogic,
    /// показує прогрес «Зібрано N/M», грає звуки (фіксація / помилка / вузол зібрано),
    /// світить лампою стану і вміє розібрати вузол кнопкою (DisassembleAll).
    /// </summary>
    public class AssemblyStation : MonoBehaviour
    {
        public List<AssemblySlot> slots = new List<AssemblySlot>();
        public TextMesh progressLabel;
        public Renderer statusLamp;
        public AudioSource audioSource;

        public Color workingColor = new Color(1.00f, 0.60f, 0.10f);   // помаранчевий: збирання триває
        public Color completeColor = new Color(0.20f, 0.90f, 0.30f);  // зелений: вузол зібрано

        public AssemblyLogic Logic { get; private set; }
        public int InstalledCount => Logic.InstalledCount;
        public int TotalCount => Logic.TotalCount;
        public bool IsComplete => Logic.IsComplete;
        public string LastMessage { get; private set; } = "";

        [Tooltip("Скільки секунд пази «не ловлять» деталі після розбирання (щоб деталь не примагнітилась назад).")]
        public float socketPauseAfterDisassembly = 1f;

        private AudioClip snapClip, wrongClip, completeClip;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            Logic = new AssemblyLogic();
            foreach (AssemblySlot slot in slots)
            {
                if (slot == null)
                    continue;
                slot.station = this;
                Logic.AddSlot(slot.slotId, slot.AcceptedPartId);
            }

            Logic.PartInstalled += (slot, part) => { LastMessage = "Встановлено: " + part; Play(snapClip); };
            Logic.PartRemoved += (slot, part) => LastMessage = "Знято: " + part;
            Logic.PartRejected += (slot, part) => { LastMessage = "Не та деталь: " + part; Play(wrongClip); };
            Logic.Completed += () => { LastMessage = "ВУЗОЛ ЗІБРАНО!"; Play(completeClip); Debug.Log("[Lab4] Вузол зібрано."); };
            Logic.ProgressChanged += (n, m) => RefreshDisplay();

            // Звуки генеруються кодом (синусоїда) — не потрібні аудіофайли.
            snapClip = ToneGenerator.Create("Snap", 880f, 0.15f);
            wrongClip = ToneGenerator.Create("Wrong", 180f, 0.35f);
            completeClip = ToneGenerator.Create("Complete", 660f, 0.6f, 990f);
            RefreshDisplay();
        }

        // ----- Виклики від пазів -----

        public void ReportInstalled(AssemblySlot slot, string partId)
        {
            InstallResult result = Logic.TryInstall(slot.slotId, partId);
            Debug.Log("[Lab4] " + slot.slotId + " <- " + partId + ": " + result + " (" + Logic.ProgressText + ")");
        }

        public void ReportRemoved(AssemblySlot slot)
        {
            if (Logic.Remove(slot.slotId))
                Debug.Log("[Lab4] Деталь знято з " + slot.slotId + " (" + Logic.ProgressText + ")");
        }

        public void ReportWrongPart(AssemblySlot slot, string partId)
        {
            Logic.CheckPart(slot.slotId, partId);
            RefreshDisplay();
        }

        /// <summary>
        /// Розбирання вузла (кнопка «РОЗІБРАТИ»): кожен сокет відпускає деталь, і вона повертається на лоток.
        /// </summary>
        public void DisassembleAll()
        {
            foreach (AssemblySlot slot in slots)
            {
                if (slot == null || slot.socket == null || !slot.socket.hasSelection)
                    continue;

                // Пауза паза: поки деталь повертається на лоток, сокет її не «ловить» знову.
                slot.socket.socketActive = false;
                var selected = new List<IXRSelectInteractable>(slot.socket.interactablesSelected);
                foreach (IXRSelectInteractable interactable in selected)
                {
                    slot.socket.interactionManager.SelectExit((IXRSelectInteractor)slot.socket, interactable);
                    var part = interactable.transform.GetComponent<AssemblyPart>();
                    if (part != null)
                        part.ReturnToTray();
                }
            }
            CancelInvoke(nameof(ReactivateSockets));
            Invoke(nameof(ReactivateSockets), socketPauseAfterDisassembly);
            LastMessage = "Вузол розібрано";
            RefreshDisplay();
            Debug.Log("[Lab4] Вузол розібрано (" + Logic.ProgressText + ")");
        }

        private void ReactivateSockets()
        {
            foreach (AssemblySlot slot in slots)
            {
                if (slot != null && slot.socket != null)
                    slot.socket.socketActive = true;
            }
        }

        /// <summary>Оновлює табло прогресу і лампу.</summary>
        public void RefreshDisplay()
        {
            if (Logic == null)
                return;
            if (progressLabel != null)
                progressLabel.text = "МОНТАЖ ВУЗЛА\n" + Logic.ProgressText + (LastMessage.Length > 0 ? "\n" + LastMessage : "");
            if (statusLamp != null)
            {
                if (block == null)
                    block = new MaterialPropertyBlock();
                Color c = Logic.IsComplete ? completeColor : workingColor;
                statusLamp.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_EmissionColor", c * (Logic.IsComplete ? 3f : 0.8f));
                statusLamp.SetPropertyBlock(block);
            }
        }

        private void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(clip);
        }
    }
}
