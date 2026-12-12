# Запуск КВАНТ без прибора

Скопируйте KvantOffline.exe в каталог, где находится папка Quant2A-Run. В ней нужны kvant4.exe, Database, локальные библиотеки BDE и IDAPI.CFG. Готовый комплект находится в [kvant-2a](https://github.com/qirrydar/kvant-2a).

На ПК для просмотра без прибора требуется [FabulaTech Virtual Serial Port Kit x64](https://www.fabulatech.com/virtual-serial-port-kit-download.html) с парой COM2 и COM3. В пробной версии срок действия ограничен. Запуск рассчитан на стандартный путь установки x64 и свободные номера портов.

При запуске программа проверяет виртуальную пару и открывает КВАНТ. Пока видна заставка, она передаёт пустые строки через COM3, чтобы завершилось ожидание ответа на COM2. Тайм-аут составляет 45 секунд. Это режим просмотра без подключённого спектрометра.

Для сборки из корня проекта в PowerShell

```powershell
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /target:winexe /platform:anycpu /out:Offline\KvantOffline.exe Offline\KvantOffline.cs
& .\EditorMirror\Build.ps1 -Check
```
