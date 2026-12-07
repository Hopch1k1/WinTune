import hashlib
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5
from zipfile import ZipFile

import msilib


def digest(path, algorithm):
    with path.open("rb") as source:
        return hashlib.file_digest(source, algorithm).digest()


def files_for_package(project, staging, scratch, x64):
    windhawk = staging / "WindHawk"
    fingerprint = hashlib.sha256()
    files = []
    for name, path in sorted((p.relative_to(windhawk).as_posix(), p) for p in windhawk.rglob("*") if p.is_file()):
        fingerprint.update(name.encode() + b"\0" + digest(path, "sha256"))
        files.append((Path("WindHawk") / name, path))
    if fingerprint.hexdigest() != "2d17f0e261b15ad87ec25d40105a70a502b364b33dd1e611f7a9ab1ab2e019d4":
        raise ValueError("Windhawk portable distribution differs from the clean staging copy")
    if not x64:
        return files

    names = ["CrystalCry.exe", "CrystalCry.Worker.exe", "CrystalCry.dll", "CrystalCry.dll.config",
             "CrystalCry.Core.dll", "CrystalCry.Services.dll", "CrystalCry.Tweaks.dll",
             "CrystalCry.deps.json", "CrystalCry.runtimeconfig.json", "Updater.exe"]
    names += ["ru-RU/" + base + ".resources.dll" for base in ("CrystalCry", "CrystalCry.Core", "CrystalCry.Services", "CrystalCry.Tweaks")]
    for name in names:
        relative = Path("CrystalCry") / name
        files.append((relative, project / relative))
    runtime = Path(scratch) / "runtime"
    archives = {
        "core-runtime.zip": "6f7241fab7a8003813c3c8a59005e368fe53525e3cf08ab1cc052103f2f422af6bd1b20b838c283283a8a709d52a6aea2379686fe6cb07cc0fa7119f2ef2b2bf",
        "desktop-runtime.zip": "702c534020ea4b29cfc3c17a6f50902d47e94776f96bbcf768ca8380b07e2e032bc5b7bd71da3120756db5c5dae7d947da68888be2b6f45865b22a8231d1082c",
    }
    for name, expected in archives.items():
        archive = staging / name
        if digest(archive, "sha512").hex() != expected:
            raise ValueError("Unexpected runtime archive: " + name)
        with ZipFile(archive) as bundle:
            bundle.extractall(runtime)
    for path in runtime.rglob("*"):
        if path.is_file():
            files.append((Path("CrystalCry") / path.relative_to(runtime), path))
    files.append((Path("CrystalCry/hostfxr.dll"), runtime / "host/fxr/9.0.20/hostfxr.dll"))
    return files


def add_payload(db, cab, payload, x64):
    tables = {name: [] for name in ("Directory", "Component", "FeatureComponents", "File")}
    dirs = {Path("."): "INSTALLDIR"}
    def identifier(path):
        return hashlib.sha256(path.as_posix().encode()).hexdigest()[:24]

    def filename(path):
        return "X" + identifier(path)[:7].upper() + "|" + path.name

    def directory(path):
        if path not in dirs:
            parent = directory(path.parent)
            dirs[path] = "D" + identifier(path)
            tables["Directory"].append((dirs[path], parent, filename(path)))
        return dirs[path]

    for path, source in sorted(payload):
        key = "F" + identifier(path)
        component = "{" + str(uuid5(NAMESPACE_URL, f"WinTune/{x64}/{path.as_posix()}")).upper() + "}"
        tables["Component"].append((key, component, directory(path.parent), 256 if x64 else 0, None, key))
        tables["FeatureComponents"].append(("Desktop", key))
        seq, _ = cab.append(str(source), path.name, key)
        tables["File"].append((key, key, filename(path), source.stat().st_size, None, None, 512, seq))
    for table, rows in tables.items():
        msilib.add_data(db, table, rows)
