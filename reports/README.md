# Звіти з лабораторних

`ЛРN_ІМ-31_Голошумов.docx` — звіт до лабораторної N. Надсилати на amons.oleksandr@edu.kpi.ua з темою `[VR_dev] ІМ-31 Голошумов Владислав: Лабораторна N`.

Звіти згенеровано з `labN/NOTES.md`, скріншотів `labN/screenshots/` і коду. Щоб перегенерувати після змін (наприклад, після нових скріншотів):

```powershell
cd reports\tools
npm install
powershell -ExecutionPolicy Bypass -File convert-images.ps1
node generate.js        # або: node generate.js 3   — лише ЛР3
```

Тексти «Завдання», «Висновки», шапка титулки (кафедра, викладач) і список лістингів — у `tools/labs-content.js`.
