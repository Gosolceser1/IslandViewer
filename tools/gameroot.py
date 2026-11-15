"""One resolver for an Anno install (Anno 1800 or Anno 117), shared by every tool script.

Lives at `tools/gameroot.py`. Importers add `tools/` to `sys.path`, because the repository runs
Python with `-I` (which drops the script directory):

    sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    import gameroot

Resolution order, for the install folder (never `maindata`, never a typed path):

    1. ANNO_GAME_DIR                 the install folder, any game
    2. ANNO1800_DIR                  kept for existing scripts and for the viewer
    3. %LOCALAPPDATA%\\IslandEditor\\game-folder.txt (the viewer's File > Open Game Folder choice)
    4. what the launchers recorded, the same sources as src/IslandEditor.Core/Games/GameInstallLocator.cs:
       every Steam library (SteamPath + libraryfolders.vdf + appmanifest_<app id>.acf installdir),
       Ubisoft Connect (HKLM ...\\Ubisoft\\Launcher\\Installs\\* InstallDir), Epic (Manifests\\*.item InstallLocation)
    5. %ProgramFiles(x86)%\\Steam\\steamapps\\common\\<install name>
    6. %ProgramFiles%\\Steam\\steamapps\\common\\<install name>

Nothing is guessed: when no candidate holds a shipped index, the error names every path tried.

The game is chosen by `--profile` (or `ANNO_PROFILE`). The table below mirrors
`src/IslandEditor.Core/Games/GameProfiles.cs`:

    GameInstallEvidence(ExecutablePath, ArchiveFolder, ConfirmingArchivePatterns, SteamAppId)

Only the 1800 profile exists in the C# `GameProfiles.All` today. The 117 row is install
*discovery*: `file_h.db` is FileDB v3 with a different schema (flat `FileMap`, FNV-1a64 keys,
three fewer attributes), and the .NET reader refuses it. Discovery never implies a decoded format.

The game *install location* is machine state, not game data; the game *content* is only ever read
from the files found here.
"""
from __future__ import annotations

import argparse
import os
from dataclasses import dataclass


@dataclass(frozen=True)
class Profile:
    """What identifies an install of one game: index, checksum, executable, confirming archive."""

    key: str
    display_name: str
    index_name: str
    checksum_name: str
    executable_path: str
    confirming_archives: tuple[str, ...]
    steam_app_id: int | None


# Order matters: with no explicit profile, 1800 is tried first so an existing 1800 run produces
# exactly the output it produced before this module learned about a second game.
PROFILES: tuple[Profile, ...] = (
    Profile(
        key="1800",
        display_name="Anno 1800",
        index_name="file.db",
        checksum_name="checksum.db",
        executable_path="Bin/Win64/Anno1800.exe",
        confirming_archives=("data0.rda",),
        steam_app_id=916440,
    ),
    Profile(
        key="117",
        display_name="Anno 117 - Pax Romana",
        index_name="file_h.db",
        checksum_name="checksum_h.db",
        executable_path="Bin/Win64/Anno117.exe",
        # Measured 2026-11-07: the shipped maindata has 42 .rda and no data0.rda; config.rda is the
        # archive the index names first. Nothing here is a guess about the format.
        confirming_archives=("config.rda",),
        steam_app_id=None,
    ),
)

_ALIASES = {
    "1800": "1800",
    "anno1800": "1800",
    "anno 1800": "1800",
    "117": "117",
    "anno117": "117",
    "anno 117": "117",
    "anno 117 - pax romana": "117",
}

# --------------------------------------------------------------------------- public API


def find_profile(name: str | None) -> Profile | None:
    """The profile named by `--profile` / ANNO_PROFILE, or None when no name is given.

    Raises ValueError for a name that is not a known profile, so a typo is not silently treated as
    "auto-detect".
    """
    if not name:
        return None
    key = _ALIASES.get(name.strip().lower())
    if key is None:
        accepted = ", ".join(profile.key for profile in PROFILES)
        raise ValueError(f"unknown game profile {name!r}; accepted: {accepted}")
    return next(profile for profile in PROFILES if profile.key == key)


def profile_argument(parser) -> None:
    """Add the standard `--profile` option to an argparse parser.

    The option stores a `Profile`, so an unknown name is rejected while the command line is parsed
    (`argparse` applies the type to a string default too, so a bad ANNO_PROFILE is caught the same
    way) and callers never re-validate.
    """
    parser.add_argument(
        "--profile",
        type=_profile_arg,
        default=os.environ.get("ANNO_PROFILE") or None,
        help="game profile: "
        + ", ".join(f"{p.key} ({p.display_name})" for p in PROFILES)
        + " (default: ANNO_PROFILE, else the first install found, 1800 first)",
    )


def profile_from_args(args) -> Profile | None:
    """The profile selected by a parsed `--profile`, or None to auto-detect."""
    return getattr(args, "profile", None)


def _profile_arg(value: str) -> Profile:
    """argparse converter: a profile name -> Profile, with the accepted names in the error."""
    try:
        profile = find_profile(value)
    except ValueError as exc:
        raise argparse.ArgumentTypeError(str(exc)) from exc
    if profile is None:
        raise argparse.ArgumentTypeError("a profile name is required")
    return profile


def install_dir(profile: Profile | None = None) -> str:
    """The install folder that actually holds `maindata` with a shipped index.

    Raises FileNotFoundError listing every candidate when none does, so a run on a machine without
    the game says so instead of failing later with a bare ENOENT on a path the user never chose.
    """
    tried = _candidates(profile)
    for candidate in tried:
        if _index_file(candidate, profile):
            return candidate
    wanted = " or ".join(f"'maindata\\{p.index_name}'" for p in ([profile] if profile else PROFILES))
    raise FileNotFoundError(
        "cannot find "
        + (f"the {profile.display_name} install" if profile else "an Anno install")
        + f": no {wanted} under any of "
        + ", ".join(repr(c) for c in tried)
        + " - set ANNO_GAME_DIR (or ANNO1800_DIR) to the install folder, or pass --profile"
    )


def maindata_file(profile: Profile | None = None) -> str:
    """The index path (`file.db` or `file_h.db`) of the install found by install_dir()."""
    path = _index_file(install_dir(profile), profile)
    if path is None:  # install_dir already guarantees one; keep the type honest
        raise FileNotFoundError("the resolved install has no maindata index")
    return path


def index_in(maindata: str, profile: Profile | None = None) -> str | None:
    """The index inside a folder that already is `maindata` (`file.db` or `file_h.db`), or None."""
    for name in [profile.index_name] if profile else [p.index_name for p in PROFILES]:
        path = os.path.join(maindata, name)
        if os.path.isfile(path):
            return path
    return None


def executable(profile: Profile | None = None) -> str | None:
    """The game executable of the resolved install, if shipped."""
    install = install_dir(profile)
    found = profile or _profile_of(install)
    if found is None:
        return None
    path = os.path.join(install, found.executable_path.replace("/", os.sep))
    return path if os.path.isfile(path) else None


# --------------------------------------------------------------------------- internals


def _explicit() -> str | None:
    """An install folder chosen by the caller, if any. ANNO_GAME_DIR wins over ANNO1800_DIR."""
    return os.environ.get("ANNO_GAME_DIR") or os.environ.get("ANNO1800_DIR")


def _steam_roots(profile: Profile | None) -> list[str]:
    """The standard Steam library roots on this machine, from the environment, per game."""
    roots = []
    names = [profile.display_name] if profile else [p.display_name for p in PROFILES]
    for variable in ("ProgramFiles(x86)", "ProgramFiles"):
        base = os.environ.get(variable)
        if not base:
            continue
        for name in names:
            roots.append(os.path.join(base, "Steam", "steamapps", "common", name))
    return roots


def _saved_choice() -> list[str]:
    """The folder the viewer's File > Open Game Folder saved for this user (GameInstallLocator.SavedChoicePath)."""
    base = os.environ.get("LOCALAPPDATA")
    if not base:
        return []
    try:
        with open(os.path.join(base, "IslandEditor", "game-folder.txt"), encoding="utf-8") as handle:
            text = handle.read().strip()
        return [text] if text else []
    except OSError:
        return []


def _registry_value(hive_name: str, key: str, value: str) -> str | None:
    try:
        import winreg
    except ImportError:
        return None
    try:
        with winreg.OpenKey(getattr(winreg, hive_name), key) as handle:
            result, _ = winreg.QueryValueEx(handle, value)
            return result if isinstance(result, str) else None
    except OSError:
        return None


def _steam_library_roots(profile: Profile | None) -> list[str]:
    """Every Steam library this user configured, then each game's installdir from its app manifest."""
    import re
    steam = _registry_value("HKEY_CURRENT_USER", r"Software\Valve\Steam", "SteamPath") \
        or _registry_value("HKEY_LOCAL_MACHINE", r"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath")
    if not steam:
        return []
    libraries = [steam]
    try:
        with open(os.path.join(steam, "steamapps", "libraryfolders.vdf"), encoding="utf-8", errors="replace") as handle:
            # VDF escapes a backslash as two backslashes.
            libraries += [path.replace("\\\\", "\\") for path in re.findall(r'"path"\s+"([^"]+)"', handle.read())]
    except OSError:
        pass
    roots = []
    for item in [profile] if profile else list(PROFILES):
        if item.steam_app_id is None:
            continue
        for library in libraries:
            try:
                with open(os.path.join(library, "steamapps", f"appmanifest_{item.steam_app_id}.acf"), encoding="utf-8", errors="replace") as handle:
                    match = re.search(r'"installdir"\s+"([^"]+)"', handle.read())
            except OSError:
                continue
            if match:
                roots.append(os.path.join(library, "steamapps", "common", match.group(1)))
    return roots


def _ubisoft_roots() -> list[str]:
    """Ubisoft Connect keeps one subkey per installed game; each is checked by its files, none is matched by id."""
    try:
        import winreg
    except ImportError:
        return []
    roots = []
    try:
        with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs") as installs:
            for index in range(winreg.QueryInfoKey(installs)[0]):
                try:
                    with winreg.OpenKey(installs, winreg.EnumKey(installs, index)) as game:
                        folder, _ = winreg.QueryValueEx(game, "InstallDir")
                        roots.append(folder.replace("/", "\\").rstrip("\\"))
                except OSError:
                    continue
    except OSError:
        return []
    return roots


def _epic_roots() -> list[str]:
    """The Epic launcher writes one JSON manifest per installed game."""
    import glob
    import json
    base = os.environ.get("ProgramData")
    if not base:
        return []
    roots = []
    for manifest in glob.glob(os.path.join(base, "Epic", "EpicGamesLauncher", "Data", "Manifests", "*.item")):
        try:
            with open(manifest, encoding="utf-8") as handle:
                location = json.load(handle).get("InstallLocation")
        except (OSError, ValueError):
            continue
        if isinstance(location, str) and location:
            roots.append(location)
    return roots


def _candidates(profile: Profile | None = None) -> list[str]:
    """Every install folder worth trying, in order, without duplicates."""
    seen = set()
    ordered = []
    explicit = _explicit()
    launchers = _saved_choice() + _steam_library_roots(profile) + _ubisoft_roots() + _epic_roots()
    for candidate in ([explicit] if explicit else []) + launchers + _steam_roots(profile):
        if not candidate:
            continue
        key = os.path.normcase(os.path.abspath(candidate))
        if key in seen:
            continue
        seen.add(key)
        ordered.append(os.path.abspath(candidate))
    return ordered


def _index_file(install: str, profile: Profile | None = None) -> str | None:
    """The index this install actually ships: `<install>\\maindata\\file.db` or `file_h.db`."""
    return index_in(os.path.join(install, "maindata"), profile)


def _profile_of(install: str) -> Profile | None:
    """The profile whose index this install folder holds, or None.

    An install whose archives also confirm the profile (the same test
    `GameInstallEvidence.IsConfirmedBy` makes) wins over one that only has the index file, so a
    folder holding a stray `file.db` next to Anno 117's archives is not mistaken for Anno 1800.
    """
    holders = [profile for profile in PROFILES if _index_file(install, profile)]
    if not holders:
        return None
    for profile in holders:
        if _confirms(install, profile):
            return profile
    return holders[0]


def _confirms(install: str, profile: Profile) -> bool:
    """An install is confirmed by its archives, the same way GameInstallEvidence confirms one."""
    maindata = os.path.join(install, "maindata")
    if not os.path.isdir(maindata):
        return False
    try:
        names = {name.lower() for name in os.listdir(maindata) if name.lower().endswith(".rda")}
    except OSError:
        return False
    return all(pattern.lower() in names for pattern in profile.confirming_archives)
