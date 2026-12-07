from ctypes import WinDLL, byref, c_uint, c_void_p
import msilib


def set_language(path):
    api = WinDLL("msi")
    handle = c_uint()
    def check(result):
        if result:
            raise OSError(result, "Windows Installer")
    check(api.MsiOpenDatabaseW(str(path), c_void_p(1), byref(handle)))
    try:
        table = path.parent / "encoding.idt"
        table.write_bytes(b"\r\n\r\n1251\t_ForceCodepage\r\n")
        check(api.MsiDatabaseImportW(handle, str(path.parent), table.name))
        check(api.MsiDatabaseCommit(handle))
    finally:
        api.MsiCloseHandle(handle)


def add_wizard(db, x64):
    msilib.add_data(db, "TextStyle", [("Normal", "Tahoma", 9, 0, 0), ("Title", "Tahoma", 13, 0, 1)])
    def page(name, title, text, first="Next", cancel="Cancel", flags=3):
        dialog = msilib.Dialog(db, name, 50, 50, 370, 208, flags, "Установка WinTune Dark", first, first, cancel)
        dialog.text("Heading", 15, 15, 342, 30, 3, "{\\Title}" + title)
        dialog.text("Description", 15, 55, 342, 60, 3, text)
        dialog.line("Footer", 0, 172, 370, 1)
        return dialog

    def button(dialog, name, x, title, following, event, arg):
        control = dialog.pushbutton(name, x, 182, 62, 18, 3, title, following)
        control.event(event, arg, ordering=1)

    welcome = page("Welcome", "Мастер установки WinTune Dark", "Программа будет доступна всем пользователям компьютера. Нажмите «Далее», чтобы проверить папку установки.")
    button(welcome, "Next", 223, "Далее >", "Cancel", "NewDialog", "Destination")
    button(welcome, "Cancel", 296, "Отмена", "Next", "EndDialog", "Exit")
    destination = page("Destination", "Где создать папку WinTune?", "Выберите родительскую папку. Мастер сам создаст в ней каталог WinTune.", first="Next")
    destination.control("Path", "PathEdit", 15, 99, 254, 18, 3, "PARENTDIR", None, "Browse", None)
    browse = destination.pushbutton("Browse", 276, 99, 80, 18, 3, "Обзор…", "Next")
    browse.event("[BROWSEDIR]", "[PARENTDIR]", ordering=1)
    browse.event("SetTargetPath", "BROWSEDIR", ordering=2)
    browse.event("SpawnDialog", "ChooseFolder", ordering=3)
    button(destination, "Back", 155, "< Назад", "Path", "NewDialog", "Welcome")
    accept = destination.pushbutton("Next", 223, 182, 62, 18, 3, "Далее >", "Cancel")
    accept.event("SetTargetPath", "PARENTDIR", ordering=1)
    accept.event("NewDialog", "Ready", ordering=2)
    button(destination, "Cancel", 296, "Отмена", "Back", "EndDialog", "Exit")

    folder = msilib.Dialog(db, "ChooseFolder", 50, 50, 370, 232, 3, "Выбор родительской папки", "Folders", "OK", "Cancel")
    folder.control("Drive", "DirectoryCombo", 15, 12, 248, 90, 3 | 0x20000 | 0x40000, "BROWSEDIR", None, "Up", None)
    folder.pushbutton("Up", 269, 12, 86, 17, 3, "На уровень выше", "Folders").event("DirectoryListUp", "0")
    folder.control("Folders", "DirectoryList", 15, 37, 340, 115, 7, "BROWSEDIR", None, "Path", None)
    folder.control("Path", "PathEdit", 15, 160, 340, 18, 3, "BROWSEDIR", None, "OK", None)
    folder.line("Footer", 0, 192, 370, 1)
    ok = folder.pushbutton("OK", 221, 202, 62, 18, 3, "Выбрать", "Cancel")
    ok.event("[PARENTDIR]", "[BROWSEDIR]", ordering=1)
    ok.event("SetTargetPath", "PARENTDIR", ordering=2)
    ok.event("EndDialog", "Return", ordering=3)
    folder.pushbutton("Cancel", 293, 202, 62, 18, 3, "Отмена", "Drive").event("EndDialog", "Return")

    components = "WinTune.exe, CrystalCry и WindHawk" if x64 else "WinTune.exe и WindHawk"
    ready = page("Ready", "Всё готово к установке", f"Конечный путь:\r\n[INSTALLDIR]\r\n\r\n{components}")
    button(ready, "Back", 155, "< Назад", "Next", "NewDialog", "Destination")
    install = ready.pushbutton("Next", 223, 182, 62, 18, 3, "Установить", "Cancel")

    install.event("EndDialog", "Return", ordering=2)
    button(ready, "Cancel", 296, "Отмена", "Back", "EndDialog", "Exit")
    maintenance = page("Maintenance", "WinTune уже установлен", "Можно восстановить установленные файлы или удалить программу.", first="Repair")
    repair = maintenance.pushbutton("Repair", 135, 182, 78, 18, 3, "Восстановить", "Remove")
    repair.event("ReinstallMode", "omus", ordering=1)
    repair.event("Reinstall", "ALL", ordering=2)
    repair.event("EndDialog", "Return", ordering=3)
    remove = maintenance.pushbutton("Remove", 223, 182, 62, 18, 3, "Удалить", "Cancel")
    remove.event("Remove", "ALL", ordering=1)
    remove.event("EndDialog", "Return", ordering=2)
    button(maintenance, "Cancel", 296, "Отмена", "Repair", "EndDialog", "Exit")
    progress = page("Progress", "Выполнение операции", "Дождитесь окончания работы Windows Installer.", first="Cancel", flags=1)
    button(progress, "Cancel", 296, "Отмена", "Cancel", "EndDialog", "Exit")
    bar = progress.control("Bar", "ProgressBar", 15, 120, 340, 12, 1, None, None, None, None)
    bar.mapping("SetProgress", "Progress")
    done = page("Finished", "Операция завершена", "Нажмите «Готово», чтобы закрыть мастер.", cancel="Next")
    button(done, "Next", 296, "Готово", "Next", "EndDialog", "Return")
    msilib.add_data(db, "InstallUISequence", [
        ("Welcome", "NOT Installed", 1220), ("Maintenance", "Installed AND NOT REMOVE AND NOT REINSTALL", 1221),
        ("Progress", None, 1250), ("Finished", None, -1)])
