namespace VolumeChanger.Core;

// One language per running instance. Replacing the window's DataContext also
// refreshes captions and accessibility labels on the existing controls.
public sealed class Strings
{
    public static Strings T { get; private set; } = new("en");
    public bool Russian { get; }
    private Strings(string language) => Russian = language == "ru";
    internal static void Use(string language) => T = new(language);

    public string Update => Russian ? "Обновить" : "Update";
    public string UpdateRequired => Russian ? "Чтобы продолжить, обнови VolumeChanger" : "Update VolumeChanger to continue";
    public string UpdateAvailable(Version? version) => Russian ? $"Доступна версия {version}" : $"Version {version} is available";
    public string UpdateHint => Russian ? "Программа перезапустится. Настройки сохранятся." : "The app will restart and keep your settings.";
    public string Updating => Russian ? "Обновление…" : "Updating…";
    public string Checking => Russian ? "Проверка…" : "Checking…";
    public string RetryUpdate => Russian ? "Повторить" : "Retry";
    public string UpdateError => Russian ? "Не удалось обновить. Проверь интернет и доступ к папке или скачай ZIP с GitHub." :
        "Update failed. Check your connection and folder permissions or download the ZIP from GitHub.";
    public string ExitApp => Russian ? "Выйти" : "Exit";

    public string Tracks => Russian ? "Треки" : "Tracks";
    public string TrackHint => Russian ? "Общие клавиши для активного плеера Windows. Работают независимо от списка приложений." :
        "Global shortcuts for the active Windows player. They work even when the app list is empty.";
    public string PreviousTrack => Russian ? "Предыдущий трек" : "Previous track";
    public string NextTrack => Russian ? "Следующий трек" : "Next track";
    public string PlayPause => Russian ? "Пауза / Продолжить" : "Play / Pause";
    public string SpaceKey => Russian ? "Пробел" : "Space";
    public string TrackError => Russian ? "Не удалось отправить команду плееру." : "Could not send the media command.";

    public string Down => Russian ? "Тише" : "Volume down";
    public string Up => Russian ? "Громче" : "Volume up";
    public string Mute => Russian ? "Вкл/выкл звук" : "Toggle mute";
    public string StepAction => Russian ? "Смена шага" : "Switch step";
    public string BadStep => Russian ? "Введите целое число от 1 до 100 для каждого шага." : "Enter a whole number from 1 to 100 for each step.";
    public string SameSteps => Russian ? "Укажите два разных значения для переключения." : "Choose two different step sizes.";
    public string MissingApps => Russian ? "Нет списка процессов." : "The process list is missing.";
    public string InvalidConfig => Russian ? "Ошибка в настройках клавиш или шага." : "The hotkey or step settings are invalid.";
    public string BadName => Russian ? "Введите имя процесса, например brave.exe, без пути." : "Enter a process name such as brave.exe without a path.";
    public string Duplicate => Russian ? "Этот процесс уже есть в списке." : "This process is already in the list.";
    public string OtherKey => Russian ? "Выберите другую клавишу." : "Press a different key.";
    public string Conflict(Shortcut key, string name, string action) => Russian ? $"Конфликт с {key} ({name} • {action}). Сначала снимите это назначение." : $"{key} is assigned to {name} • {action}. Clear that shortcut first.";
    public string AlreadyRunning => Russian ? "VolumeChanger уже работает. Закройте другую версию перед запуском." : "VolumeChanger is already running. Close the other window first.";
    public string KeyboardUnavailable => Russian ? "Не удалось включить горячие клавиши." : "Could not enable keyboard shortcuts.";
    public string StartPlayback => Russian ? "Запустите воспроизведение" : "Start playback in the app";
    public string SaveFailed => Russian ? "Не удалось сохранить настройки. " : "Could not save settings. ";
    public string NoDevices => Russian ? "Нет устройств воспроизведения." : "No audio output devices found.";
    public string DeviceUnavailable => Russian ? "Недоступно одно из аудиоустройств." : "An audio device is unavailable.";
    public string NoMixer => Russian ? "Нет доступа к микшеру Windows." : "Cannot access the Windows volume mixer.";
    public string SettingsFile => Russian ? "Файл настроек" : "Settings file";
    public string Mixer => Russian ? "Микшер" : "Mixer";
    public string AddProcess => Russian ? "Добавить процесс" : "Add process";
    public string FirstProcess => Russian ? "Добавьте первый процесс" : "Add your first process";
    public string EmptyHint => Russian ? "Укажите имя .exe, чтобы настроить громкость и клавиши." : "Enter an .exe name to set up volume and shortcuts.";
    public string Close => Russian ? "Закрыть" : "Close";
    public string Running => Russian ? "Запущенные процессы" : "Running processes";
    public string FirstStep => Russian ? "Первый шаг" : "First step";
    public string SecondStep => Russian ? "Второй шаг" : "Second step";
    public string FirstPercent => Russian ? "Первый шаг в процентах" : "First step in percent";
    public string SecondPercent => Russian ? "Второй шаг в процентах" : "Second step in percent";
    public string RecordHint => Russian ? "Зажмите клавиши вместе и отпустите для сохранения.\nНапример, K+L или Ctrl+Shift+K." : "Hold the keys together and release to save.\nTry K+L or Ctrl+Shift+K.";
    public string RecordHelp => Russian ? "Esc — отменить    ·    Delete — снять назначение" : "Esc to cancel    ·    Delete to clear";
    public string Defaults => Russian ? "По умолчанию" : "Reset to defaults";
    public string Cancel => Russian ? "Отмена" : "Cancel";
    public string Step => Russian ? "Шаг" : "Step";
    public string EditSteps => Russian ? "Настроить шаги громкости" : "Edit volume steps";
    public string EditProcess => Russian ? "Изменить процесс" : "Edit process";
    public string RemoveProcess => Russian ? "Удалить процесс" : "Remove process";
    public string Volume => Russian ? "Громкость приложения" : "App volume";
    public string Clear => Russian ? "Снять назначение" : "Clear shortcut";
    public string Assign => Russian ? "Назначить" : "Assign";
    public string EditKey(Shortcut key) => Russian ? $"Изменить {key}" : $"Change {key}";
    public string AssignKey => Russian ? "Назначить клавишу" : "Assign a shortcut";
    public string Waiting => Russian ? "Ожидание звука" : "Waiting for audio";
    public string Muted => Russian ? "Звук выключен" : "Muted";
    public string Active => Russian ? "В микшере Windows" : "In Windows mixer";
    public string Unmute => Russian ? "Включить звук" : "Unmute";
    public string MuteSound => Russian ? "Выключить звук" : "Mute";
    public string ControlOff => Russian ? "Управление отключено" : "Control off";
    public string ControlOn => Russian ? "Управление включено" : "Control on";
    public string TurnOn => Russian ? "Включить управление громкостью и горячие клавиши" : "Enable volume control and shortcuts";
    public string TurnOff => Russian ? "Отключить управление громкостью и горячие клавиши" : "Disable volume control and shortcuts";
    public string NoAudioHint => Russian ? "Чтобы настроить громкость, запустите воспроизведение в приложении." : "Start playback in the app to adjust its volume.";
    public string SavedHint => Russian ? "Клавиши работают и при свёрнутом окне. Настройки сохраняются автоматически." : "Shortcuts work when minimized. Settings are saved automatically.";
    public string ControlHint => Russian ? "Включите переключатель у нужного процесса, чтобы управлять громкостью." : "Turn on the switch next to a process to control its volume.";
    public string Remove => Russian ? "Удалить" : "Remove";
    public string Add => Russian ? "Добавить" : "Add";
    public string Save => Russian ? "Сохранить" : "Save";
    public string ProcessHint => Russian ? "Введите имя файла, например brave.exe, или выберите процесс из списка." : "Enter a filename such as brave.exe or select a running process.";
    public string RemoveTitle => Russian ? "Удалить процесс?" : "Remove process?";
    public string RemoveHint(string name) => Russian ? $"{name} и его назначения будут удалены из микшера VolumeChanger. Само приложение останется открытым." : $"This removes {name} and its shortcuts from VolumeChanger. The app will stay open.";
    public string VolumeSteps => Russian ? "Шаги громкости" : "Volume steps";
    public string StepsHint => Russian ? "Введите два разных целых числа от 1 до 100." : "Enter two different whole numbers from 1 to 100.";
    public string RecordTitle => Russian ? "Нажмите клавишу или сочетание" : "Press a key or combination";
    public string WaitingKey => Russian ? "Жду нажатия…" : "Waiting for keys…";
    public string Cleared => Russian ? "Назначение снято" : "Shortcut cleared";
    public string NoWin => Russian ? "Выберите сочетание без клавиши Windows." : "Choose a shortcut without the Windows key.";
    public string ConsoleRequired => Russian ? "Запустите VolumeChanger.CMD.exe в интерактивной консоли." : "Run VolumeChanger.CMD.exe in an interactive console.";
    public string ExitKey => Russian ? "Нажмите любую клавишу для выхода." : "Press any key to exit.";
    public string KeyInChord => Russian ? "Клавиша входит в сочетание. Для управления меню нажмите Esc." : "That key is part of a shortcut. Press Esc to use the menu.";
    public string NeedProcess => Russian ? "Сначала добавьте процесс клавишей 2." : "Press 2 to add a process first.";
    public string StepPrompt => Russian ? "Enter оставляет текущее значение. Для отмены введите /." : "Press Enter to keep a value or type / to cancel.";
    public string StepSaved(int step) => Russian ? $"Шаги сохранены. Выбран шаг {step}%." : $"Steps saved. Active step is {step}%.";
    public string InMixer => Russian ? "В микшере" : "In the mixer";
    public string NamePrompt => Russian ? "Имя процесса (например, brave.exe) или Enter для отмены" : "Process name (e.g. brave.exe) or Enter to cancel";
    public string NumberPrompt => Russian ? "Номер процесса" : "Process number";
    public string BadNumber => Russian ? "Неверный номер." : "Invalid number.";
    public string ConfirmRemoval(string name) => Russian ? $"Удалить {name} и его назначения? Enter — да, другая клавиша — нет." : $"Remove {name} and its shortcuts? Press Enter to confirm or any other key to cancel.";
    public string CmdRecord => Russian ? "Нажмите одну клавишу или зажмите несколько вместе, например K+L." : "Press one key or hold several together, e.g. K+L.";
    public string CmdRelease => Russian ? "Отпустите для сохранения. Del — снять, Esc — отменить." : "Release to save. Del to clear, Esc to cancel.";
    public string Assigned(Shortcut key) => Russian ? $"Назначено {key}." : $"Assigned {key}.";
    public string Updated => Russian ? "Настройки обновлены." : "Settings updated.";
    public string CmdPaused => Russian ? "Режим меню — Esc для возврата к горячим клавишам" : "Menu mode — press Esc to resume shortcuts";
    public string Selected(int index, int total) => Russian ? $"Выбран процесс {index} из {total}" : $"Process {index} of {total}";
    public string CmdShortcuts(string name, int a, int b) => Russian ? $"Назначения для {name}    •    Шаги {a}% и {b}%" : $"Shortcuts for {name}    •    Steps {a}% and {b}%";
    public string Unassigned => Russian ? "Не назначено" : "Not assigned";
    public string CmdEmpty => Russian ? "Список пуст. Нажмите 2, чтобы добавить процесс." : "No processes. Press 2 to add one.";
    public string Menu1 => Russian ? "[1] Изменить процесс    [2] Добавить     [3] Выбрать по номеру" : "[1] Edit process        [2] Add          [3] Select by number";
    public string Menu2 => Russian ? "[8] Удалить             [9] Смена шага   [S] Настроить шаги" : "[8] Remove              [9] Switch step  [S] Edit steps";
    public string Menu3 => Russian ? "[−/+] Громкость         [M] Звук         [Esc] Режим меню" : "[−/+] Volume            [M] Mute         [Esc] Menu mode";
    public string Menu4 => Russian ? "[0] Выход               [↑/↓] Выбрать    [4–7] Изменить клавиши" : "[0] Exit                [↑/↓] Select     [4–7] Edit shortcuts";
    public string Menu5 => Russian ? "[T] Вкл/выкл управление [L] English" : "[T] Toggle control      [L] Русский";
}
