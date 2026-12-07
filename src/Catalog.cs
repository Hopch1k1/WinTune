using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace WinTune
{
    public sealed class Entry
    {
        public string Id, Group, Detail, Action, Target, Arguments, Key, Name, Value;
        public string Title { get; set; }
        public string Source { get; set; }
        public RegistryValueKind Kind;
        public string[] Members;
        public int Min = 10240, Max = int.MaxValue;
        public bool Machine, PickColor;
        public bool Available(int build) { return build >= Min && build <= Max; }
    }

    public sealed class Catalog
    {
        public readonly List<Entry> Items = new List<Entry>();
        string source, group;
        const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer";
        const string Advanced = Explorer + @"\Advanced";
        const string Windows = @"Software\Microsoft\Windows\CurrentVersion\";
        const string Policy = @"Software\Policies\Microsoft\Windows\";
        const string SystemProfile = @"Software\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";

        Entry Add(string id, string title, string detail, string action)
        {
            var item = new Entry { Id = id, Title = title, Detail = detail, Group = group, Source = source, Action = action };
            Items.Add(item);
            return item;
        }

        void Reg(string id, string title, string detail, string key, string name, string value,
                 bool machine = false, bool numeric = true, int min = 10240, int max = int.MaxValue)
        {
            var e = Add(id, title, detail, "reg");
            e.Key = key;
            e.Name = name;
            e.Value = value;
            e.Kind = numeric ? RegistryValueKind.DWord : RegistryValueKind.String;
            e.Machine = machine;
            e.Min = min;
            e.Max = max;
        }

        void Tool(string id, string title, string detail, string target, string args = "", int min = 10240)
        {
            var e = Add(id, title, detail, "tool");
            e.Target = target;
            e.Arguments = args;
            e.Min = min;
        }

        void Companion(string id, string title, string detail)
        {
            Add(id, title, detail, "crystal");
        }

        void Inventory(string id, string title, string detail)
        {
            Add(id, title, detail, "info");
        }

        public Catalog()
        {
            group = "Настройки";
            source = "CrystalCry · системные настройки";
            Reg("AddEndTaskOption", "Завершение задачи с панели задач", "Добавляет пункт в меню запущенного приложения.", Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", "1", min: 22631);
            Reg("DisableFrequentFolders", "Скрыть часто открываемые папки", "Убирает автоматически составленный список из быстрого доступа.", Explorer, "ShowFrequent", "0");
            Reg("RemoveExplorerSelection", "Убрать флажки выбора файлов", "В Проводнике останется обычное выделение мышью и клавиатурой.", Advanced, "AutoCheckSelect", "0");
            Reg("TrueThisPC", "Открывать «Этот компьютер»", "При запуске Проводника показывает диски и устройства.", Advanced, "LaunchTo", "1");
            Reg("JpegWallpaperQuality", "Сохранить качество JPEG-обоев", "Устанавливает качество импорта 100%. После применения выберите обои заново.", @"Control Panel\Desktop", "JPEGImportQuality", "100");
            Reg("RemoveLearnPictureIcon", "Скрыть значок сведений об обоях", "Скрывает значок Windows Spotlight на рабочем столе.", Explorer + @"\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}", "1", min: 22621);
            Reg("DisableWidgetsPanel", "Отключить виджеты Windows 11", "Задаёт политику для всего компьютера. Применимость политики зависит от редакции Windows.", @"Software\Policies\Microsoft\Dsh", "AllowNewsAndInterests", "0", true, min: 22000);
            Reg("DisableNotificationCenter", "Скрыть центр уведомлений", "Скрывает пользовательский центр уведомлений с помощью политики оболочки.", Policy + "Explorer", "DisableNotificationCenter", "1");
            Reg("ColorAreaSelection","Цвет рамки выделения","Выберите цвет выделения области для классической оболочки Windows. Цвет применяется после повторного входа.",@"Control Panel\Colors","HotTrackingColor","0 102 204",numeric:false);
            Items.Last().PickColor = true;
            Reg("ColorTextSelection","Цвет фона выделенного текста","Выберите цвет подсветки для приложений, использующих системную палитру. Цвет применяется после повторного входа.",@"Control Panel\Colors","Hilight","0 120 215",numeric:false);
            Items.Last().PickColor = true;
            Companion("AdvancedMemory","Параметры управления памятью","Открывает CrystalCry. Состав профиля определяется исходной программой.");
            Companion("ClassicWin11ContextMenu","Классическое контекстное меню","Откройте одноимённый твик в CrystalCry на совместимой сборке Windows 11.");
            Companion("DisableHibernation","Управление гибернацией","Изменение влияет на гибернацию и быстрый запуск. Выполняется в CrystalCry.");
            Tool("EnableHAGS","Аппаратное планирование GPU","В системных параметрах графики выберите аппаратное планирование. Windows показывает переключатель для поддерживаемых драйверов. Требуется перезагрузка.","ms-settings:display-advancedgraphics",min:19041);
            Companion("GPUPanels","Энергосбережение AMD и NVIDIA","Параметры профиля видеодрайвера для подключённой видеокарты.");
            Companion("IncreaseBootSpeed","Настройки загрузки Windows","Параметры запуска из системной коллекции CrystalCry.");
            Companion("InstallPowerScheme","Профили питания CrystalCry","Профили энергосбережения и производительности для ПК и ноутбуков.");
            Companion("InstallVC","Компоненты Visual C++","Установка библиотек времени выполнения через исходное приложение.");
            Companion("QuantumSeparation","Планирование времени процессора","Разделение процессорного времени между задачами.");
            Companion("RemoveDirsQuickAccess","Папки быстрого доступа","Выбор папок в разделе быстрого доступа Проводника.");
            Companion("RemoveDirsThisPC","Папки в разделе «Этот компьютер»","Настройка набора папок на главной странице.");
            Companion("RemoveShortcutIcon","Стрелки на ярлыках","Настройка наложения значков ярлыков.");
            Companion("ReservedStorage","Зарезервированное хранилище","Управление местом, которое Windows резервирует для обслуживания.");
            Companion("ServiceMemoryCleaner","Служба очистки памяти","Параметры фоновой службы CrystalCry.");
            Companion("ServiceTempCleaner","Служба очистки временных файлов","Автоматическая очистка средствами CrystalCry.");
            Companion("ServiceTimerResolution","Разрешение системного таймера","Фоновый компонент для управления запросом разрешения таймера.");
            Tool("SetDirectPlayComponent","Компонент DirectPlay","В окне компонентов Windows раскройте «Компоненты прежних версий» и выберите DirectPlay.", "OptionalFeatures.exe");
            Tool("SetTempVariables","Переменные TEMP и TMP","В свойствах системы откройте «Переменные среды». Можно выбрать отдельный путь для пользователя.", "SystemPropertiesAdvanced.exe");
            Tool("SetVisualEffectsOptions","Визуальные эффекты","Выбор анимаций, теней, сглаживания и других эффектов в диалоге быстродействия.", "SystemPropertiesPerformance.exe");
            Companion("SmallerWindowIcons","Размер кнопок окна","Изменяет размеры кнопок управления окном в поддерживаемых приложениях.");
            Tool("WindowsActivation","Состояние активации Windows","Просмотр лицензии и ввод собственного ключа в параметрах Windows.", "ms-settings:activation");
            Tool("DisableRecall","Параметры Recall","Открывает управление снимками на совместимых Copilot+ PC с установленным Recall.", "ms-settings:privacy-recall", min: 26100);
            Inventory("DisableDriveCacheFlushing","Сброс кэша записи диска","В исходном наборе есть изменение политики сброса кэша. Потеря питания может привести к потере записей.");
            Inventory("DisableSmartAppControl","Smart App Control","В исходном наборе есть отключение проверки приложений.");
            Inventory("DisableSmartScreen","Microsoft Defender SmartScreen","В исходном наборе есть отключение проверки репутации.");
            Inventory("DisableWindowsUpdates","Центр обновления Windows","В исходном наборе есть удаление компонентов обновления.");
            Inventory("OffUAC","Контроль учётных записей","В исходном наборе есть отключение запросов UAC.");
            Inventory("RemoveDefender","Microsoft Defender","В исходном наборе есть удаление антивируса.");
            Inventory("RunAsTI","Запуск с правами TrustedInstaller","В исходном наборе есть запуск стороннего файла с системными привилегиями.");

            CrystalRegistry();
            Extras();
            Integrations();
            group = "Подборки";
            source = "WinTune";
            Profile("work-files","Проводник для работы с файлами","Показывает расширения, открывает диски при запуске и убирает флажки выбора.","extensions","TrueThisPC","RemoveExplorerSelection");
            Profile("less-content","Меньше предложений","Убирает рекламный идентификатор, персонализированные советы и предложения в Проводнике.","AdvertisingInfo_Enabled","Privacy_TailoredExperiencesWithDiagnosticDataEnabled","syncnotices");
            Profile("quiet-explorer","Чистый быстрый доступ","Скрывает автоматически подобранные папки и список последних файлов.","DisableFrequentFolders","recent");
        }

        void Profile(string id,string title,string description,params string[] members)
        {
            Add(id,title,description,"profile").Members = members;
        }

        void CrystalRegistry()
        {
            source = "CrystalCry · реестр";
            string game = SystemProfile + @"\Tasks\Games";
            Inventory("Games_GPUPriority","Приоритет GPU для профиля Games","Microsoft указывает, что планировщик MMCSS игнорирует параметр GPU Priority.");
            Reg("Games_Priority","Приоритет CPU для профиля Games","Изменяет параметры приложений, использующих задачу MMCSS Games.",game,"Priority","6",true);
            Inventory("Games_SFIOPriority","Приоритет ввода-вывода Games","Microsoft указывает, что планировщик MMCSS игнорирует параметр SFIO Priority.");
            Reg("BackgroundAccessApplications_GlobalUserDisabled","Фоновая работа приложений","Ограничивает фоновую работу приложений Windows 10. Уведомления могут запаздывать.",Windows+"BackgroundAccessApplications","GlobalUserDisabled","1",max:21999);
            Reg("Search_BackgroundAppGlobalToggle","Фоновые приложения в Windows 10","Изменяет переключатель фоновой работы в пользовательском разделе Search.",Windows+"Search","BackgroundAppGlobalToggle","0",max:21999);
            Reg("GameDVR_AllowGameDVR","Запись игровых клипов","Отключает захват игр политикой для компьютера.",Policy+"GameDVR","AllowGameDVR","0",true);
            Reg("DataCollection_AllowTelemetry","Уровень диагностических данных","Запрашивает минимальный уровень диагностики. Допустимый минимум зависит от редакции.",Policy+"DataCollection","AllowTelemetry","0",true);
            Reg("System_PublishUserActivities","Публикация действий пользователя","Отключает публикацию событий истории действий на поддерживаемых версиях.",Policy+"System","PublishUserActivities","0",true,min:17134);
            Reg("System_UploadUserActivities","Отправка истории действий","Отключает отправку действий через политику Windows.",Policy+"System","UploadUserActivities","0",true,min:17134);
            Reg("Privacy_TailoredExperiencesWithDiagnosticDataEnabled","Советы на основе диагностики","Отключает персонализацию предложений по диагностическим данным.",Windows+"Privacy","TailoredExperiencesWithDiagnosticDataEnabled","0",min:15063);
            Reg("AdvertisingInfo_Enabled","Рекламный идентификатор","Запрещает приложениям использовать рекламный идентификатор пользователя.",Windows+"AdvertisingInfo","Enabled","0");
            Reg("ContentDeliveryManager_ContentDeliveryAllowed","Предлагаемое содержимое","Отключает доставку предложений через ContentDeliveryManager.",Windows+"ContentDeliveryManager","ContentDeliveryAllowed","0");
            Reg("Mouse_MouseSpeed","Ускорение указателя","Выключает повышенную точность указателя.",@"Control Panel\Mouse","MouseSpeed","0",numeric:false);
            Reg("Serialize_Startupdelayinmsec","Задержка запуска программ","Убирает задержку запуска приложений оболочкой. На медленном диске нагрузка при входе может вырасти.",Explorer+@"\Serialize","StartupDelayInMSec","0");
            Reg("Desktop_MenuShowDelay","Меню без задержки","Устанавливает нулевую задержку раскрытия классических меню.",@"Control Panel\Desktop","MenuShowDelay","0",numeric:false);
            Reg("Desktop_HungAppTimeout","Определение зависшего окна","Порог ответа приложения составит одну секунду.",@"Control Panel\Desktop","HungAppTimeout","1000",numeric:false);
            Reg("Mouse_MouseHoverTime","Событие наведения без задержки","Изменяет время ожидания для приложений, использующих системный таймер наведения.",@"Control Panel\Mouse","MouseHoverTime","0",numeric:false);
            Reg("KeyboardResponse_Flags","Фильтрация ввода","Выключает фильтрацию повторных нажатий и связанные флаги доступности.",@"Control Panel\Accessibility\Keyboard Response","Flags","0",numeric:false);
            Reg("MouseKeys_Flags","Управление мышью с клавиатуры","Сбрасывает флаги функции Mouse Keys.",@"Control Panel\Accessibility\MouseKeys","Flags","0",numeric:false);
            Reg("StickyKeys_Flags","Залипание клавиш","Сбрасывает флаги залипания и горячей клавиши вызова.",@"Control Panel\Accessibility\StickyKeys","Flags","0",numeric:false);
            Reg("ToggleKeys_Flags","Звук клавиш блокировки","Сбрасывает флаги озвучивания Caps Lock, Num Lock и Scroll Lock.",@"Control Panel\Accessibility\ToggleKeys","Flags","0",numeric:false);
            Reg("Explorer_NoInternetOpenWith","Поиск программы для неизвестного файла","Отключает предложение искать приложение для файла в интернете.",Windows+@"Policies\Explorer","NoInternetOpenWith","1");
            Reg("Rules_NumberOfSIUFInPeriod","Запросы обратной связи","Задаёт нулевое количество запросов SIUF.",@"Software\Microsoft\Siuf\Rules","NumberOfSIUFInPeriod","0");
            Reg("Rules_PeriodInNanoSeconds","Период запросов SIUF","Задаёт нулевое значение периода для механизма запросов обратной связи.",@"Software\Microsoft\Siuf\Rules","PeriodInNanoSeconds","0");
            Reg("PowerThrottling_PowerThrottlingOff","Энергосбережение фоновых процессов","Отключает Power Throttling на уровне компьютера. Расход батареи может вырасти.",@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling","PowerThrottlingOff","1",true,min:16299);
            Reg("MemoryManagement_LargeSystemCache","Обычный режим системного кэша","Выбирает стандартный для клиентской Windows режим кэша.",@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management","LargeSystemCache","0",true);
            Reg("Desktop_WaitToKillAppTimeout","Тайм-аут закрытия приложений","Выделяет приложениям пять секунд на завершение сеанса. Сохранение больших документов может потребовать больше времени.",@"Control Panel\Desktop","WaitToKillAppTimeout","5000",numeric:false);
            Reg("Psched_NonBestEffortLimit","Лимит резервирования полосы QoS","Запрашивает нулевой предел для резервируемой полосы QoS. Может повлиять на приложения, запрашивающие гарантированную полосу.",Policy+"Psched","NonBestEffortLimit","0",true);
            Reg("SystemProfile_NetworkThrottlingIndex","Сетевой лимит MMCSS","Выключает сетевое ограничение мультимедийного планировщика. Под сетевой нагрузкой может измениться плавность воспроизведения.",SystemProfile,"NetworkThrottlingIndex","-1",true);
            Reg("FileSystem_NtfsDisableLastAccessUpdate","Метки последнего доступа NTFS","Переводит обновление времени доступа к файлам в отключённый пользовательский режим. Влияет на программы, использующие эти метки.",@"SYSTEM\CurrentControlSet\Control\FileSystem","NtfsDisableLastAccessUpdate","-2147483647",true,min:17134);
            Tool("UserGpuPreferences_DirectXUserGlobalSettings","Оптимизация игр в оконном режиме","Параметры графики Windows позволяют изменить оптимизацию совместимых оконных игр, сохранив остальные настройки DirectX.","ms-settings:display-advancedgraphics",min:22621);
            string[,] refs = {
                {"MemoryManagement_FeatureSettingsOverride","Защита процессора · переопределение"}, {"MemoryManagement_FeatureSettingsOverrideMask","Защита процессора · маска"},
                {"Kernel_DisableMitigations","Защита ядра"}, {"System_DisableFullscreenOptimizations","Полноэкранная оптимизация"},
                {"DiagTrack_ShowedToastAtLevel","Уведомление о диагностике"}, {"WindowsStore_AutoDownload","Автообновление приложений Store"},
                {"SystemProfile_SystemResponsiveness","Резерв времени процессора MMCSS"},
                {"Maintenance_MaintenanceDisabled","Автоматическое обслуживание"}, {"Desktop_AutoEndTasks","Принудительное закрытие программ"},
                {"TCPIP_TCPNoDelay","Алгоритм Нейгла"}, {"TCPIP_TcpAckFrequency","Частота подтверждений TCP"}, {"TCPIP_TcpDelAckTicks","Задержка подтверждений TCP"}
            };
            for (int i=0; i<refs.GetLength(0); i++)
                Inventory(refs[i,0],refs[i,1],"Параметр из каталога CrystalCry. В WinTune доступен для ознакомления.");
        }

        void Extras()
        {
            source = "WinTune";
            Reg("extensions","Показывать расширения файлов","Показывает полный суффикс имени, например .jpg или .exe.",Advanced,"HideFileExt","0");
            Reg("hidden","Показывать скрытые файлы","Отображает файлы с атрибутом «Скрытый».",Advanced,"Hidden","1");
            Reg("fullpath","Полный путь в заголовке Проводника","Показывает полный путь там, где оболочка поддерживает классический заголовок.",Explorer+@"\CabinetState","FullPath","1");
            Reg("recent","Скрыть недавние файлы","Убирает список последних файлов с главной страницы Проводника.",Explorer,"ShowRecent","0");
            Reg("syncnotices","Скрыть уведомления поставщиков синхронизации","Убирает предложения поставщиков облачных хранилищ внутри Проводника.",Advanced,"ShowSyncProviderNotifications","0",min:14393);
            Reg("seconds","Секунды в часах Windows 10","Добавляет секунды в системные часы на классической панели задач.",Advanced,"ShowSecondsInSystemClock","1",min:14393,max:21999);
            Reg("align","Панель задач слева","Выравнивает кнопки панели задач Windows 11 по левому краю.",Advanced,"TaskbarAl","0",min:22000);
            Reg("taskview","Скрыть кнопку представления задач","Сочетание Win+Tab остаётся доступным.",Advanced,"ShowTaskViewButton","0");
            Reg("transparency","Выключить прозрачность","Убирает прозрачность системных поверхностей.",Windows+@"Themes\Personalize","EnableTransparency","0");
            Reg("darkapps","Тёмная тема приложений","Выбирает тёмную тему для приложений, учитывающих системный цвет.",Windows+@"Themes\Personalize","AppsUseLightTheme","0",min:14393);
            Reg("compact","Компактные строки Проводника","Уменьшает расстояние между строками в Windows 11.",Advanced,"UseCompactMode","1",min:22000);
            Reg("multitaskbar","Панель задач только на основном экране","Скрывает дополнительные панели задач при использовании нескольких мониторов.",Advanced,"MMTaskbarEnabled","0");
            group = "Инструменты";
            Tool("startup","Автозагрузка","Проверьте приложения, которые запускаются при входе в систему.","ms-settings:startupapps",min:17134);
            Tool("storage","Использование диска","Объём по категориям и очистка временных файлов в параметрах Windows.","ms-settings:storagesense");
            Tool("drives","Оптимизация дисков","Штатная утилита Windows определяет тип накопителя и подходящий способ обслуживания.","dfrgui.exe");
            Tool("power","Схемы электропитания","Выберите доступную схему и настройте сон или отключение дисплея.","powercfg.cpl");
            Tool("reliability","Журнал стабильности","Сбои приложений и Windows на временной шкале.","perfmon.exe","/rel");
            Tool("resources","Монитор ресурсов","Текущая загрузка процессора, памяти, диска и сети по процессам.","resmon.exe");
            Tool("game","Игровой режим","Настройка игрового режима в параметрах Windows.","ms-settings:gaming-gamemode",min:15063);
            Tool("graphics","Выбор GPU для приложений","Выберите приложение и предпочтительный графический процессор.","ms-settings:display-advancedgraphics",min:17134);
            Tool("restore","Точки восстановления","Создание и просмотр точек на дисках с включённой защитой системы.","SystemPropertiesProtection.exe");
            Tool("services","Диспетчер служб","Открывает штатную консоль управления службами Windows.","services.msc");
        }

        void Integrations()
        {
            group = "Windhawk";
            source = "Windhawk 1.7.3";
            Tool("wh-open","Установленные моды","Открывает окно Windhawk для управления модами, их параметрами и обновлениями.","windhawk");
            Tool("wh-browse","Каталог модов","Поиск модов по названию, просмотр описаний и поддерживаемых версий Windows.","https://windhawk.net/mods");
            Tool("wh-tray","Запустить в области уведомлений","Запускает Windhawk в фоне.","windhawk","-tray-only");
            Tool("wh-safe","Безопасный режим","Открывает Windhawk с параметром безопасного режима.","windhawk","-safe-mode");
            Tool("wh-restart","Перезапустить Windhawk","Перезапускает приложение и его моды.","windhawk","-restart");
            Tool("wh-exit","Завершить Windhawk","Отправляет работающему экземпляру команду выхода.","windhawk","-exit");
            Tool("wh-edit","Редактор и сборка модов","В клиенте Windhawk доступны исходники, редактирование, сборка, журнал и параметры мода.","windhawk");
            Tool("wh-preferences","Параметры клиента","В разделе настроек Windhawk доступны язык, проверка обновлений, значок в трее и режим разработчика.","windhawk");
            Tool("wh-advanced","Журнал и фильтры процессов","В расширенных настройках Windhawk доступны детализация журнала, списки процессов и параметры запуска модов.","windhawk");
            group = "CrystalCry";
            source = "CrystalCry 1.8.1";
            Tool("cc-open","Открыть CrystalCry","Открывает установленное приложение или приложенную копию.","crystal");
            Tool("cc-profiles","Профили оптимизации","Выбор профиля производительности, энергосбережения или пользовательской конфигурации в CrystalCry.","crystal");
            Tool("cc-backup","Резервные копии CrystalCry","В настройках CrystalCry выберите восстановление предыдущих настроек.","crystal");
        }
    }
}

