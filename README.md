# KFA2 RTX 3060 RGB

Set a static color or switch off the LEDs on a **KFA2 GeForce RTX 3060 12 GB** from PowerShell. Each command saves the setting on the card and exits. The setting survived a reboot on the tested card. No background process, startup task or Xtreme Tuner installation is required.

[Українська інструкція](#ukrainian) · [Source code](./kfa2.cs)

## Quick start

1. Save [kfa2.exe](./kfa2.exe) to a folder on your PC. On GitHub, open the file and choose **Download raw file**.
2. Open that folder in File Explorer, right-click an empty area and choose **Open in Terminal**. Use PowerShell.
3. Run one of the commands below.

| Command | Result |
| --- | --- |
| `.\kfa2.exe 00FF00` | Static green |
| `.\kfa2.exe FF8000` | Static orange |
| `.\kfa2.exe off` | LEDs off |

Use six hexadecimal digits in **RRGGBB** order, without a leading `#`. Each pair sets one channel from `00` to `FF`. Uppercase and lowercase both work. To turn the LEDs back on, run a color command.

The program prints the applied color (for example, `#00FF00`) or `off`. Each successful command writes to the controller's persistent memory. Avoid running it in a loop.

## Compatibility

- 64-bit Windows, .NET Framework 4.8 and an NVIDIA driver with `nvapi64.dll`.
- Tested PCI device `10DE:2503`, subsystem `10DE:1522`, lighting controller signature `0x30` at I²C address `0x23`.
- The program requires exactly one matching GPU and checks the controller before writing. Other RTX 3060 variants may use different hardware.

## Troubleshooting

| Exit code | Meaning | What to do |
| --- | --- | --- |
| `0` | The command succeeded. | The program has exited. |
| `1` | GPU detection, driver access, verification or saving failed. | Check the PCI IDs and NVIDIA driver. Close other lighting tools before retrying. |
| `2` | Invalid arguments. | Supply exactly one argument, either six hex digits or `off`. |

PowerShell exposes the last exit code as `$LASTEXITCODE`. Application error messages are in Ukrainian. If a save fails, the LEDs may change temporarily.

## Build from source

In PowerShell, run this command from the folder containing `kfa2.cs`. The compiler writes `kfa2.exe` to that folder.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /unsafe /optimize+ /codepage:65001 kfa2.cs
```

The program uses NVAPI to access the lighting controller. See the [NVIDIA I²C structure](https://docs.nvidia.com/nvapi/structNV__I2C__INFO__V3.html) and the [OpenRGB discussion of the GALAX/KFA2 Ampere protocol](https://gitlab.com/CalcProgrammer1/OpenRGB/-/merge_requests/2938).

---

<a id="ukrainian"></a>

## Інструкція українською

Утиліта задає статичний колір або вимикає підсвітку **KFA2 GeForce RTX 3060 12 GB**. Вона зберігає налаштування в пам’яті контролера й завершує роботу. На перевіреній карті налаштування збереглося після перезавантаження ПК. Xtreme Tuner і автозапуск не потрібні.

1. Завантажте [kfa2.exe](./kfa2.exe). На GitHub відкрийте файл і натисніть **Download raw file**.
2. Відкрийте папку з файлом у Провіднику. Клацніть правою кнопкою миші на вільному місці й виберіть **Відкрити в терміналі**.
3. У PowerShell виконайте одну з команд.

| Команда | Результат |
| --- | --- |
| `.\kfa2.exe 00FF00` | Статичний зелений |
| `.\kfa2.exe FF8000` | Статичний помаранчевий |
| `.\kfa2.exe off` | Підсвітку вимкнено |

Для власного кольору введіть шість шістнадцяткових цифр **RRGGBB** без символу `#`. Кожна пара задає інтенсивність червоного, зеленого або синього від `00` до `FF`. Щоб знову ввімкнути підсвітку, задайте колір. Кожна успішна команда записує налаштування в пам’ять контролера, тому уникайте запуску в циклі.

Потрібні 64-розрядна Windows, .NET Framework 4.8 і драйвер NVIDIA. Утиліта перевіряє ідентифікатори карти `10DE:2503` та `10DE:1522` і підпис контролера. Інші модифікації RTX 3060 можуть відрізнятися.

У разі успіху утиліта виводить колір або `off`. Код завершення `1` означає помилку доступу до карти, перевірки чи збереження. Перевірте модель карти й драйвер, закрийте інші програми керування підсвіткою. Код `2` означає, що слід перевірити формат команди.
