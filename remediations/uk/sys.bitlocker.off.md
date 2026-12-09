## Що це означає

Системний диск не зашифрований (або шифрування призупинене). Якщо ноутбук чи диск вкрадуть або загублять, усі файли можна прочитати, просто підключивши диск до іншого комп'ютера, — пароль Windows тут не допоможе.

## Перед початком

- **Головне — ключ відновлення.** Під час шифрування Windows видасть ключ відновлення з 48 цифр. Без нього після заміни плати, оновлення BIOS чи збою дані не відкрити ніяк. Збережіть ключ **не на цьому самому диску**: в обліковому записі Microsoft, роздрукуйте або запишіть на флешку, яку зберігаєте окремо.
- BitLocker є у Windows Pro, Enterprise та Education. У Windows Home є лише «Шифрування пристрою», і то не на всіх комп'ютерах. Якщо немає ні того, ні іншого, ця знахідка не виправляється без переходу на Windows Pro.
- Шифрування займає від кількох хвилин до кількох годин, але комп'ютером можна користуватися під час нього. Ноутбук підключіть до живлення.
- Знадобляться права адміністратора.

## Кроки у вікнах Windows

1. Спершу перевірте стан командою з першого блоку наступного розділу. Якщо диск уже зашифрований, а захист лише призупинено, достатньо команди `Resume-BitLocker` — далі нічого робити не треба.
2. **Windows Home:** відкрийте **Параметри → Конфіденційність і захист → Шифрування пристрою** (у Windows 10: **Оновлення та безпека → Шифрування пристрою**) і ввімкніть. Ключ відновлення збережеться в обліковому записі Microsoft — перевірте це на сайті account.microsoft.com/devices/recoverykey.
3. **Windows Pro:** натисніть **Win+R**, введіть `control /name Microsoft.BitLockerDriveEncryption` і натисніть Enter.
4. Біля системного диска натисніть **Увімкнути BitLocker**.
5. Збережіть ключ відновлення (в обліковий запис Microsoft, у файл на іншому диску чи флешці, або роздрукуйте).
6. Виберіть **«Шифрувати лише використаний простір»** і **«Новий режим шифрування»**, потім **Почати шифрування**.

## Команди PowerShell

Запустіть PowerShell від імені адміністратора. Подивіться стан шифрування системного диска:

```powershell
Get-BitLockerVolume -MountPoint $env:SystemDrive | Select-Object MountPoint, VolumeStatus, ProtectionStatus, EncryptionPercentage
```

Якщо `VolumeStatus` = `FullyEncrypted`, а `ProtectionStatus` = `Off` — захист призупинено, відновіть його:

```powershell
Resume-BitLocker -MountPoint $env:SystemDrive
```

Якщо диск не зашифрований (Windows Pro) — додайте ключ відновлення й увімкніть шифрування:

```powershell
Add-BitLockerKeyProtector -MountPoint $env:SystemDrive -RecoveryPasswordProtector
Enable-BitLocker -MountPoint $env:SystemDrive -TpmProtector -UsedSpaceOnly
```

Покажіть ключ відновлення, щоб записати його (рядок `RecoveryPassword`):

```powershell
(Get-BitLockerVolume -MountPoint $env:SystemDrive).KeyProtector | Where-Object KeyProtectorType -eq RecoveryPassword | Select-Object KeyProtectorId, RecoveryPassword
```

## Як перевірити

Повторіть першу команду: `ProtectionStatus` має бути `On`, а `EncryptionPercentage` дійде до `100`. Запустіть WinAudit ще раз: знахідки «Системний диск не зашифрований» не буде.

## Якщо щось пішло не так

- Під час завантаження Windows просить ключ відновлення — введіть збережені 48 цифр. Якщо ключ у обліковому записі Microsoft, його видно на account.microsoft.com/devices/recoverykey з телефона.
- `Enable-BitLocker` пише про відсутність TPM — у комп'ютера немає модуля безпеки або його вимкнено в налаштуваннях UEFI (BIOS). Увімкніть TPM (часто він називається «PTT» чи «fTPM») або зверніться до фахівця.
- Щоб розшифрувати диск назад (не рекомендовано), виконайте `Disable-BitLocker -MountPoint $env:SystemDrive`.
