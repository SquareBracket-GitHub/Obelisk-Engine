"""Publish three package-consumer layouts and verify the original SkiaSharp notices."""
import argparse
import json
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[2]


def run(*args, cwd):
    subprocess.run(args, cwd=cwd, check=True)


def verify(feed, version, work, sdk):
    # Consumers must not inherit MSBuild files from a checkout containing TMPDIR.
    for name in ("Directory.Build.props", "Directory.Build.targets"):
        (work / name).write_text("<Project />", encoding="utf-8")
    if sdk:
        (work / "global.json").write_text(json.dumps({"sdk": {"version": sdk, "rollForward": "disable"}}))
    run("dotnet", "--version", cwd=work)
    config = work / "NuGet.Config"
    config.write_text(
        '<configuration><packageSources><clear/>'
        + (f'<add key="candidate" value="{escape(str(feed))}"/>' if feed else '')
        + '<add key="public" value="https://api.nuget.org/v3/index.json"/>'
        '</packageSources></configuration>',
        encoding="utf-8",
    )
    tools = work / "tools"
    run("dotnet", "tool", "install", "Obelisk.Cli", "--version", version,
        "--tool-path", str(tools), "--configfile", str(config), cwd=work)
    cli = str(tools / ("obelisk.exe" if os.name == "nt" else "obelisk"))

    for case in ("VanillaOnly", "TextOnly", "WithTextProject"):
        run(cli, "new", case, cwd=work)
        project = work / case
        csproj = project / f"{case}.csproj"
        if case == "TextOnly":
            csproj.write_text(csproj.read_text(encoding="utf-8").replace(
                "Obelisk.Vanilla", "Obelisk.Plugins.Text"))
            (project / "Program.cs").write_text(
                'Console.WriteLine(typeof(Obelisk.Plugins.Text.DynamicFont).Name);\n')
        elif case == "WithTextProject":
            library = work / "FancyTextPlugin"
            library.mkdir()
            (library / "FancyTextPlugin.csproj").write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                '<TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup>'
                f'<PackageReference Include="Obelisk.Plugins.Text" Version="[{version}]" />'
                '</ItemGroup></Project>')
            (library / "FontType.cs").write_text(
                'public static class FontType { public static System.Type Value => '
                'typeof(Obelisk.Plugins.Text.DynamicFont); }\n')
            run("dotnet", "add", str(csproj), "reference", str(library / "FancyTextPlugin.csproj"), cwd=project)
        run(cli, "build", "--runtime", "win-x64", cwd=project)
        output = project / "artifacts" / "build" / "win-x64"
        for name in ("LICENSE.txt", "THIRD-PARTY-NOTICES.txt"):
            original = ROOT / "licenses" / "skiasharp" / name
            notice = output / "licenses" / "skiasharp" / name
            if notice.read_bytes().replace(b"\r\n", b"\n") != original.read_bytes().replace(b"\r\n", b"\n"):
                raise RuntimeError(f"{case}: {name} differs from the original notice")
        entries = [path.name for path in (output / "licenses" / "skiasharp").iterdir()]
        if sorted(entries) != ["LICENSE.txt", "THIRD-PARTY-NOTICES.txt"]:
            raise RuntimeError(f"{case}: expected exactly one copy of each SkiaSharp notice")
        print(f"PASS: {case} on {os.name}", flush=True)


parser = argparse.ArgumentParser()
parser.add_argument("--feed", type=lambda value: Path(value).resolve())
parser.add_argument("--version", default="1.0.1")
parser.add_argument("--sdk")
args = parser.parse_args()
with TemporaryDirectory(prefix="obelisk-skia-publish-") as temp:
    verify(args.feed, args.version, Path(temp), args.sdk)
