<p align="center"><img src="docs/images/neverscreen.png" width="80" alt="Ворон NeverScreen"></p>
<h1 align="center">NeverScreen</h1>
<p align="center">Выделите часть экрана, отметьте главное и скопируйте снимок — прямо на рабочем столе.</p>
<p align="center"><a href="https://github.com/Archi-Tezz/NeverScreen/releases/latest/download/NeverScreen.exe"><img src="docs/images/download-windows.png" width="304" alt="Скачать для Windows"></a></p>
<p align="center">Windows 10 и 11 · Archi x NeverMoreTeam</p>

<p align="center"><a href="#русский">Русский</a> · <a href="#english">English</a></p>

## Русский

**NeverScreen 2.1.** Исправлены рывки при выделении, перемещении и изменении размера рамки. Сообщить о проблеме можно через [GitHub Issues](https://github.com/Archi-Tezz/NeverScreen/issues).

![Рамка с восемью ручками выделяет карту высот. Панель NeverScreen находится справа под нижним краем.](docs/images/selection.png)

## Быстрый старт

1. Скачайте [NeverScreen.exe из последнего релиза](https://github.com/Archi-Tezz/NeverScreen/releases/latest/download/NeverScreen.exe) и запустите его. Появится значок ворона в области уведомлений.
2. Нажмите **PrtScn** и выделите область мышью. Потяните за край или угол, если нужно поправить размер.
3. Нанесите правки и нажмите **Ctrl+C**. Вставьте готовый снимок в нужное приложение через **Ctrl+V**.

EXE можно запускать отдельно. Для установки с автозапуском скачайте исходники через **Code → Download ZIP**, распакуйте архив и выполните команды из раздела «Сборка и установка».

## Как изменить область скриншота

В режиме **«Выбор»** зажмите левую кнопку на свободном месте внутри выделения и перетащите рамку. Если захватить нарисованный объект, переместится объект. После перемещения **Ctrl+Z** возвращает рамку на прежнее место. Правки сохраняют свои координаты на исходном экране.

![Рамка NeverScreen перемещается с графика на соседнюю часть документа](docs/images/move-selection.gif)

В версии 1.4.7 при перемещении обновляется затронутая часть экрана, а частые движения мыши объединяются. Это уменьшает нагрузку при перетаскивании больших выделений.

После захвата потяните за любую сторону или угол рамки. За углом открывается соседняя часть исходного экрана. Пока вы тянете, рядом отображается размер в пикселях. График, текст и добавленная стрелка сохраняют размер и положение.

| Исходное выделение | После расширения вправо и вниз |
|---|---|
| ![В рамке график со стрелкой](docs/images/area-before.png) | ![Та же стрелка указывает на ту же точку, а в рамку теперь входят расстояние, набор высоты и подпись](docs/images/area-after.png) |

![Перетаскивание за нижний правый угол расширяет рамку в двух направлениях](docs/images/area-corner.gif)

<details><summary>Посмотреть, как расширить только по горизонтали</summary>

![Перетаскивание за правую сторону открывает соседнюю колонку](docs/images/area-edge.gif)

</details>

**Esc** во время перетаскивания возвращает прежнюю рамку. После отпускания мыши изменение отменяется через **Ctrl+Z**. **Ctrl+C** копирует итоговую область вместе с правками.

## Перевод прямо на снимке

Выделите абзац целиком и нажмите **EN**. В версии 1.2.2 NeverScreen объединяет соседние строки перед переводом, поэтому сервис получает предложение вместе с его продолжением. Русский текст размещается поверх исходных строк.

![Запись работы NeverScreen 1.2.2: пользователь выделяет семь английских строк о подготовке карт к поездке и нажимает EN. В той же рамке появляется русский абзац.](docs/images/paragraph-translation.gif)

В записи фраза *«choose the language you want to use on the road»* перенесена на вторую строку. Перевод сохраняет её смысл целиком: «выберите язык, который хотите использовать в пути».

**Пример коротких подписей**

| До нажатия EN | После перевода |
|:---:|:---:|
| ![Исходные строки Please open the settings и Save your changes](docs/images/translate-before.png) | ![В той же рамке появились строки «Откройте настройки» и «Сохраняйте ваши изменения»](docs/images/translate-after.png) |

**Ctrl+C** копирует снимок с переводом, **Ctrl+Z** возвращает оригинал. Для копирования только текста выберите **⋯ → Скопировать текст перевода**. Режим с отдельной карточкой доступен через **⋯ → Перевести в карточке**.

Для распознавания нужен английский компонент Windows OCR. Изображение обрабатывается на компьютере. После нажатия кнопки распознанный текст передаётся в **MyMemory** через интернет. В версии 1.2.1 мелкие буквы увеличиваются перед распознаванием, панель показывает ход перевода, а при сбое сервиса уже переведённые строки сохраняются.

**Смешанный английский и русский текст.** В версии 1.4.5 при наличии русского компонента Windows OCR NeverScreen дополнительно распознаёт кириллицу на устройстве. Строки, которые русский OCR определил как преимущественно русские, исключаются из английского перевода. Это помогает сохранить уже существующий русский текст рядом с английскими абзацами. Если на снимке несколько одинаковых надписей, программа повторно использует результат одного запроса в рамках операции.

Для этой дополнительной проверки установите компонент распознавания текста для русского языка в настройках языков Windows. Распознавание зависит от качества изображения и может ошибаться на неоднозначных надписях. Перевод по-прежнему требует интернета и подчиняется ограничениям MyMemory.

## Правки на снимке

**Текст.** Выберите значок текста и щёлкните в нужном месте. При наборе видны надпись и курсор поверх снимка. Текст по умолчанию белый. **Enter** завершает ввод, **Shift+Enter** добавляет строку, **Esc** отменяет ввод. Повторно нажмите значок текста, чтобы выбрать размер и цвет для следующих надписей. Готовый текст можно перетащить в режиме «Выбор» и удалить клавишей **Delete**.

![Набор белого текста непосредственно поверх выделенного снимка](docs/images/inline-text.gif)

**Стрелки.** Выберите значок стрелки и проведите от начала к острию. Толщина по умолчанию — 2 пикселя. Повторно нажмите значок стрелки, чтобы выбрать 1, 2, 3, 4 или 6 пикселей для следующих стрелок. В режиме «Выбор» стрелку можно захватить за линию и переместить.

Стрелка отмечает вершину на графике, а мозаика скрывает код группы. Потяните угол рамки, чтобы захватить больше карты: обе правки останутся на своих местах.

![Стрелка указывает на вершину перевала, а поле с кодом группы пикселизировано.](docs/images/annotation.png)

## Захват

Нажмите **PrtScn**, протяните рамку мышью и отпустите кнопку. У рамки появится панель инструментов. Рисуйте прямо внутри рамки. **Ctrl+C** копирует область вместе с правками и закрывает оверлей. **Esc** закрывает оверлей без копирования. Оверлей охватывает виртуальный рабочий стол. Исходные пиксели берутся из кадра, снятого до появления затемнения.

На ноутбуках **Fn+PrtScn** работает, когда прошивка выдаёт обычное событие Print Screen. Запасная комбинация — **Ctrl+Alt+F8**. В меню трея показаны доступные клавиши. Программа сначала пробует RegisterHotKey. Если PrtScn уже занят, она устанавливает обработчик одиночного Print Screen на время работы.

## Редактор

Наведите мышь на значок, чтобы увидеть его назначение. На панели находятся выбор объекта, кисть, стрелка, текст, пикселизация и обрезка. В меню **⋯** доступны остальные инструменты, цвет, толщина, вставка файла и повтор действия. Выберите объект, чтобы открыть его поворот и масштабирование в этом меню.

| Действие | Управление |
|---|---|
| Изменить размер с сохранением правок | Потяните край или угол рамки. Стрелки и мозаика сохраняют координаты. **Esc** во время перетаскивания отменяет его, **Ctrl+Z** после отпускания отменяет изменение размера. |
| Выделить заново | **R**, первая кнопка панели или перетаскивание вне рамки. Пока новая рамка не подтверждена, **Esc** возвращает прежнюю область с правками. |
| Скопировать весь снимок и закрыть редактор | **Ctrl+C** или золотая кнопка с двумя листами. При ошибке буфера окно остаётся открытым. |
| Скопировать весь снимок и продолжить работу | **Enter** |
| Скопировать объект или выделенную область | **Ctrl+Shift+C**. Для прямоугольного фрагмента используйте **⋯ → Область**. |
| Вставить из Windows / из внутреннего буфера | **Ctrl+V / Ctrl+Shift+V**. Внутренний буфер общий для всех окон. |
| Сохранить PNG | **Ctrl+S** или значок дискеты |
| Отменить / повторить | **Ctrl+Z / Ctrl+Y** |
| Сила пикселизации | Нажмите значок мозаики повторно и выберите слабую (5 px), среднюю (12 px) или сильную (28 px). Чтобы изменить существующую мозаику, выберите её стрелкой и нажмите значок мозаики. Ctrl+Z отменяет изменение. |
| Скрыть или вернуть панель | **Tab** |
| Изменить масштаб просмотра | **Ctrl+колесо** меняет масштаб просмотра, до 800%. |
| Переместиться по большому снимку | Колесо — по вертикали, Shift+колесо — по горизонтали. Перетаскивание средней кнопкой мыши — в любом направлении. |

При открытии один пиксель снимка занимает один физический пиксель экрана. Инструменты редактируют исходное разрешение независимо от масштаба просмотра. Увеличение целыми кратными показывает исходную сетку пикселей. Форматы PNG и полноцветный DIB сохраняют текст рабочего стола в исходном качестве. Для получения дополнительных деталей увеличьте текст в исходном приложении до захвата.

Папка и шаблон имени файла доступны в подменю «Сохранение» в трее. По умолчанию используется папка «Изображения → NeverScreen». Маркеры шаблона **{date}** и **{time}** подставляют дату и время. При совпадении имени программа добавляет порядковый номер.

## Сборка и установка

Требуется Windows с .NET Framework 4.8 и Windows PowerShell. Используются системные Windows Forms, GDI+ и компилятор C# из .NET Framework. Если среда отсутствует, установите .NET Framework 4.8. Пакеты NuGet не требуются.

В PowerShell из папки с исходниками выполните

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

Сборка создаёт **NeverScreen.exe** типа Windows Application. Установка копирует его в `%LOCALAPPDATA%\Programs\NeverScreen`, добавляет ярлык **NeverScreen.lnk** в папку автозагрузки текущего пользователя и запускает приложение в трей. Для обновления сначала выберите «Выход» в меню трея. Для переносного запуска достаточно открыть собранный EXE.

Чтобы отключить автозапуск, откройте **Win+R → shell:startup** и удалите **NeverScreen.lnk**. Для удаления программы выберите «Выход» и удалите установленную папку NeverScreen. Настройки хранятся в `HKCU\Software\NeverScreen`, сохранённые снимки — в выбранной папке.

## Исходники

- **App.cs** — точка входа, трей, глобальные клавиши, DPI, захват рабочего стола и настройки.
- **Editor.cs** — интерфейс, инструменты, история изменений и внутренний буфер.
- **Imaging.cs** — рисование слоёв, преобразования координат, обработка растров и системный буфер обмена.

- **ToolButton.cs** — значки и анимация наведения.
- **FrameGrip.cs** — изменение размера выделения за стороны и углы.
- **Translation.cs** — локальное распознавание текста и запросы к сервису перевода.

## English

**NeverScreen 2.1.** This release fixes jerky updates when selecting, moving, or resizing a capture region. Please report problems through [GitHub Issues](https://github.com/Archi-Tezz/NeverScreen/issues). The application interface is in Russian.

### Download and get started

1. Download [NeverScreen.exe](https://github.com/Archi-Tezz/NeverScreen/releases/latest/download/NeverScreen.exe) and run it on Windows 10 or 11. Its raven icon appears in the notification area.
2. Press **PrtScn**, drag to select a region, and release. On laptops, **Fn+PrtScn** works when the keyboard sends the standard Print Screen event. **Ctrl+Alt+F8** is a fallback. Double-clicking the tray icon also starts a capture.
3. Use the toolbar next to the selection. Hover over an icon for its Russian tooltip.
4. Press **Ctrl+C** or click the gold copy button to copy the edited capture and close the overlay. Paste it with **Ctrl+V** in your destination app.

### Selection and editing

| Action | How to use it |
|---|---|
| Resize the selection | Drag a side or corner. Existing annotations stay at their screen coordinates. Press **Esc** while dragging to cancel or **Ctrl+Z** afterwards to undo. |
| Move the selection | In Select mode, drag an empty area inside the frame. Drag an annotation to move that object instead. |
| Start a new selection | Press **R**, use the first toolbar button, or drag outside the frame. While selecting again, **Esc** restores the previous selection and edits. |
| Add text | Choose the text icon and click inside the capture. Type directly over the image. **Enter** commits, **Shift+Enter** inserts a line and **Esc** cancels. White is the default. Click the text icon again to choose the size or color for future text. |
| Draw | Choose brush, arrow, line or rectangle. Line and rectangle are in the **⋯** menu. Click the arrow icon again to set its width. Use **⋯** to change stroke color or width. |
| Blur or pixelate | Select the tool and drag a rectangle. Blur is in **⋯**. Click the pixelation icon again to choose a strength. To change an existing pixelated area, select it and click the pixelation icon. |
| Crop | Choose the crop icon and drag the new frame. |
| Move, rotate, resize or delete an object | Choose Select and drag the object. Rotation and proportional scaling are in **⋯ → Выбранный объект**. **Delete** removes the selected object. |
| Paste an image | Use **Ctrl+V** for the Windows clipboard or **⋯ → Вставить файл…** for a file. |
| Copy part or an object | Select an object or choose **⋯ → Область** and drag a region, then press **Ctrl+Shift+C**. With no selection, this copies the canvas. **Ctrl+Shift+V** pastes from the internal editor clipboard, which remains available until the application exits. |
| Undo / redo | **Ctrl+Z / Ctrl+Y**. |
| Copy without closing | **Enter** copies the entire capture. **Ctrl+C** copies and closes. |
| Save | **Ctrl+S** or the disk icon saves a PNG in the configured folder. |
| Hide or show the toolbar | **Tab**. |
| Navigate the preview | **Ctrl+mouse wheel** changes zoom. Mouse wheel scrolls vertically, **Shift+wheel** horizontally, and middle-button drag pans. |

### Translation and image quality

Select English text and click **EN**. Windows OCR runs locally, then the recognized text is sent to **MyMemory** over the internet and the Russian translation is drawn over the original lines. **Ctrl+Z** restores the original. **⋯ → Скопировать текст перевода** copies the translated text, and **⋯ → Перевести в карточке** opens a translation card.

Install the English Windows OCR language component for recognition. An installed Russian OCR component helps exclude existing Russian text on mixed-language captures. OCR and translation can make mistakes, and MyMemory applies request limits. The image stays on the device, but recognized text is sent to the service after pressing **EN**.

PNG and the clipboard's full-color DIB preserve the capture at its original pixel dimensions. Translation overlays and other edits are rendered onto that image.

### Save settings, startup and removal

Right-click the tray icon and open **Сохранение** to set the folder and filename template. The default folder is Pictures → NeverScreen. Use **{date}** and **{time}** in the template. A numeric suffix prevents overwriting an existing file.

The downloaded EXE can run portably. To install it for the current Windows user with startup enabled, download the source archive via **Code → Download ZIP**, extract it, open PowerShell in that folder, and run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

Building requires Windows PowerShell, .NET Framework 4.8, its C# compiler, and the system Windows metadata files. No NuGet packages are needed. The installer copies the EXE to `%LOCALAPPDATA%\Programs\NeverScreen`, adds a shortcut to the current user's Startup folder, and starts the tray app. Exit the running app through its tray menu before updating.

To disable startup, open **Win+R → shell:startup** and delete **NeverScreen.lnk**. To remove the app, exit it and delete its installed folder. Settings are stored in `HKCU\Software\NeverScreen`; saved captures remain in the configured folder.
