"""Render the published Advanced intro with its own player at its native 50 Hz."""
import io
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
from xml.sax.saxutils import escape
from zipfile import ZipFile

port = Path(__file__).resolve().parents[2]
workspace = port.parent
tools = workspace / ".tools"
reference = workspace / "Ambermoonnetrepo/Ambermoon.net-immersive-ui"
release = tools / "releases/immersive-v1.2.0/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64"
scratch = tools / "ambermoon-port/intro-source"
assets = port / "game/art/title"
pin = "75447000f2a8eccc08c01a9993d474c8b72645be"
dotnet = tools / "dotnet/dotnet.exe"


def build():
    source = scratch / "source"
    source.mkdir(parents=True, exist_ok=True)
    archive = subprocess.check_output(["git", "-c", f"safe.directory={reference.as_posix()}",
                                       "-C", reference, "archive", "--format=zip", pin, "Ambermoon.net"])
    with ZipFile(io.BytesIO(archive)) as zipped:
        for member in zipped.namelist():
            path = Path(member)
            if member.endswith("/") or (path.suffix not in (".cs", ".resx", ".ico", ".png", ".pyr")
                                           and path.parts[1] != "Resources"):
                continue
            target = source.joinpath(*path.parts[1:])
            if not target.resolve().is_relative_to(source.resolve()):
                raise ValueError(member)
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(zipped.read(member))
    window = source / "GameWindow.cs"
    code = window.read_text(encoding="utf-8-sig")
    for before, after in (
        ("            window.SwapBuffers();", "            CaptureIntroFrame();\n            window.SwapBuffers();"),
        ("            else if (intro != null)\n                intro.Update(delta);",
         "            else if (intro != null)\n            {\n                // The capture render callback advances the intro.\n            }"),
        ("var options = new WindowOptions(true,", "var options = new WindowOptions(false,"),
        ("new WindowDimension(Width, Height), 60.0, 120.0, api", "new WindowDimension(320, 200), 0.0, 0.0, api"),
    ):
        if code.count(before) != 1:
            raise RuntimeError(f"Unexpected reference code for {before.strip()}")
        code = code.replace(before, after)
    window.write_text(code, encoding="utf-8")
    shutil.copyfile(Path(__file__).with_name("FrameCapture.cs"), source / "FrameCapture.cs")
    libraries = [p for p in release.glob("*.dll") if p.stem.startswith(("Ambermoon", "Silk.")) and p.stem != "Ambermoon.net"]
    libraries += [release / f"{p}.dll" for p in ("Newtonsoft.Json", "NLayer", "StbImageSharp", "SonicArranger",
                                                 "System.Drawing.Common", "System.Resources.Extensions",
                                                 "System.Collections.Immutable", "System.Reflection.Metadata")]
    refs = "\n".join(f'<Reference Include="{p.stem}"><HintPath>{escape(str(p))}</HintPath></Reference>' for p in libraries)
    (source / "Capture.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <OutputType>Exe</OutputType>
        <TargetFramework>net9.0</TargetFramework>
        <AssemblyName>Ambermoon.net</AssemblyName>
        <RootNamespace>Ambermoon</RootNamespace>
        <DefineConstants>WINDOWS</DefineConstants>
        <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
        <NuGetAudit>false</NuGetAudit>
    </PropertyGroup>
    <ItemGroup>
        {refs}
        <EmbeddedResource Include="Resources/app.ico;Resources/logo.pyr;Resources/song.pyr;Resources/windowIcon.png" />
    </ItemGroup>
</Project>
""", encoding="utf-8")
    env = {**os.environ, "DOTNET_ROOT": str(tools / "dotnet"), "DOTNET_CLI_HOME": str(tools / "dotnet-home"),
           "NUGET_PACKAGES": str(tools / "dotnet-home/.nuget/packages")}
    subprocess.run([dotnet, "build", source / "Capture.csproj", "-c", "Release", "--nologo"], env=env, check=True)
    return source / "bin/Release/net9.0/Ambermoon.net.dll"


def render(code, language, index):
    dest = scratch / language
    shutil.copytree(release, dest, dirs_exist_ok=True)
    shutil.copyfile(code, dest / "Ambermoon.net.dll")
    config = dict(Width=320, Height=200, WindowMode=0, GameVersionIndex=index, UsePatcher=False,
                  Music=False, Volume=0, ShowIntro=True, ShowFantasyIntro=False, ShowPyrdacorLogo=False,
                  ShowAdvancedLogo=False, GraphicFilter=0, FirstStart=False)
    (dest / "ambermoon.cfg").write_text(json.dumps(config), encoding="utf-8")
    profile = dest / "profile"
    profile.mkdir(exist_ok=True)
    raw = dest / "intro.rgb"
    raw.unlink(missing_ok=True)
    env = {**os.environ, "AMBERMOON_INTRO_CAPTURE": str(raw), "APPDATA": str(profile), "LOCALAPPDATA": str(profile)}
    with (dest / "capture.log").open("w") as log:
        subprocess.run([dest / "Ambermoon.net.exe", "--version", str(index), "--no-patcher"], cwd=dest,
                       env=env, stdout=log, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL,
                       timeout=180, check=True, creationflags=subprocess.CREATE_NO_WINDOW)
    if "intro frames." not in (dest / "capture.log").read_text(encoding="utf-8"):
        raise RuntimeError(f"Incomplete {language} capture. See {dest / 'capture.log'}.")
    encode(language)


def encode(language):
    raw = scratch / language / "intro.rgb"
    frames, remainder = divmod(raw.stat().st_size, 320*200*3)
    if frames == 0 or remainder:
        raise ValueError(f"{raw} ends partway through a frame.")
    duration = f"{frames/50:.2f}"
    with TemporaryDirectory(dir=scratch) as temp:
        encoded = Path(temp) / f"intro-{language}.ogv"
        subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-f", "rawvideo", "-pixel_format", "rgb24",
                        "-video_size", "320x200", "-framerate", "50", "-i", raw,
                        "-i", port / "game/audio/song_033.ogg",
                        "-vf", "vflip,scale=640:400:flags=neighbor,format=yuv420p", "-c:v", "libtheora", "-q:v", "9",
                        "-af", f"asetpts=N/SR/TB,adelay=20:all=1,apad=whole_dur={duration}", "-c:a", "libvorbis", "-q:a", "4",
                        "-t", duration, encoded], check=True)
        encoded.replace(assets / encoded.name)


if __name__ == "__main__":
    if "--encode-only" in sys.argv:
        for language in ("en", "de"):
            encode(language)
    else:
        code = build()
        if "--build-only" not in sys.argv:
            for language, index in (("en", 6), ("de", 5)):
                render(code, language, index)
