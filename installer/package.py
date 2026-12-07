from pathlib import Path
from wizard import add_wizard, set_language
import msilib
from payload import add_payload, files_for_package
from msilib import schema, sequence
from tempfile import TemporaryDirectory


def package(build, x64):
    name = "WinTune.Dark.msi" if x64 else "WinTune.Dark.x86.msi"
    program_files = "ProgramFiles64Folder" if x64 else "ProgramFilesFolder"
    product = "{13DD5691-4677-4139-BB74-D11378A59292}" if x64 else "{051D061F-0182-4B58-A387-6A60F2B04944}"
    component = "{38723EB2-BB14-4074-A308-BFE311EE73D5}" if x64 else "{1A2A999E-5357-49B9-BAF1-21217B1CB2C5}"
    exe = build / "WinTune.exe"
    with TemporaryDirectory(dir=build) as scratch:
        path = Path(scratch) / name
        db = msilib.init_database(str(path), schema, "WinTune Dark", product, "0.1.5", "WinTune")
        del db
        set_language(path)
        db = msilib.OpenDatabase(str(path), msilib.MSIDBOPEN_TRANSACT)
        db.OpenView("UPDATE Property SET Value='1049' WHERE Property='ProductLanguage'").Execute(None)
        summary = db.GetSummaryInformation(20)
        summary.SetProperty(msilib.PID_TEMPLATE, ("x64" if x64 else "Intel") + ";1049")
        summary.SetProperty(msilib.PID_WORDCOUNT, 2)
        summary.Persist()
        del summary

        def add(table, rows):
            msilib.add_data(db, table, rows)

        add("Property", [("ALLUSERS", "1"), ("INSTALLLEVEL", "1"), ("DefaultUIFont", "Normal"), ("SecureCustomProperties", "PARENTDIR;PREVIOUSVERSIONS"),
                         ("UpgradeCode", "{FA0A8C69-D499-4014-A01C-A574BF185FA7}")])
        add("Upgrade", [("{FA0A8C69-D499-4014-A01C-A574BF185FA7}", None, "0.1.5", None, 0, None, "PREVIOUSVERSIONS")])
        add("Directory", [("TARGETDIR", None, "SourceDir"), (program_files, "TARGETDIR", "."),
                          ("BROWSEDIR", program_files, "."), ("PARENTDIR", program_files, "."), ("INSTALLDIR", "PARENTDIR", "WinTune"), ("ProgramMenuFolder", "TARGETDIR", ".")])
        add("Feature", [("Desktop", None, "WinTune Dark", None, 1, 1, "INSTALLDIR", 0)])
        add("Component", [("DesktopApp", component, "INSTALLDIR", 256 if x64 else 0, None, "WinTuneExe")])
        add("FeatureComponents", [("Desktop", "DesktopApp")])
        cabinet = msilib.CAB("WinTune.cab")
        order, key = cabinet.append(str(exe), exe.name, "WinTuneExe")
        add("File", [(key, "DesktopApp", "WinTune.exe", exe.stat().st_size, "0.1.0.0", None, 512, order)])
        add_payload(db, cabinet, files_for_package(build.parent, build / "staging", scratch, x64), x64)
        add("Shortcut", [("StartWinTune", "ProgramMenuFolder", "WinTune", "DesktopApp", "Desktop",
                          None, None, None, None, None, 1, "INSTALLDIR")])
        add("InstallExecuteSequence", [(name, condition, 1510 if name == "RemoveExistingProducts" else order)
                                       for name, condition, order in sequence.InstallExecuteSequence])
        add("InstallUISequence", [row for row in sequence.InstallUISequence if row[2] > 0])
        add_wizard(db, x64)
        add("AdminExecuteSequence", sequence.AdminExecuteSequence)
        add("AdminUISequence", [row for row in sequence.AdminUISequence if row[2] > 0])
        cabinet.commit(db)
        del db
        path.replace(build / name)


if __name__ == "__main__":
    build = Path(__file__).resolve().parents[1] / "build"
    for x64 in (True, False):
        package(build, x64)
