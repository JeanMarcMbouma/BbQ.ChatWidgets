"""Pack the Release build and check the full NuGet release before publishing."""
import subprocess
import sys
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZipFile

# Explicit publication allowlist. Samples and test projects must never ship.
PACKAGES = (
    "BbQ.ChatWidgets",
    "BbQ.ChatWidgets.Blazor",
    "BbQ.ChatWidgets.Reporting.Live",
    "BbQ.LlamaCpp",
    "BbQ.ChatWidgets.Interactions",
    "BbQ.ChatWidgets.Mcp",
    "BbQ.ChatWidgets.AGUi",
    "BbQ.ChatWidgets.A2UI",
)


def pack(version, output):
    libraries = {p.stem for p in Path(".").glob("BbQ.*/*.csproj")
                 if not p.stem.endswith(".Tests")}
    if libraries != set(PACKAGES):
        raise SystemExit(f"Review the NuGet release list: {sorted(libraries ^ set(PACKAGES))}")

    # BbQ.LlamaCpp is outside the solution.
    subprocess.run(["dotnet", "build", "BbQ.LlamaCpp", "-c", "Release",
                    "-warnaserror", f"-p:Version={version}"], check=True)
    for name in PACKAGES:
        subprocess.run(["dotnet", "pack", f"{name}/{name}.csproj", "--no-build",
                        "-c", "Release", "-o", str(output), f"-p:Version={version}",
                        f"-p:PackageVersion={version}"], check=True)


def verify(version, output):
    expected = {f"{name}.{version}.{ext}" for name in PACKAGES for ext in ("nupkg", "snupkg")}
    actual = {p.name for p in output.glob("*.*nupkg")}
    if actual != expected:
        raise SystemExit(f"Missing or unexpected NuGet files: {sorted(actual ^ expected)}")

    for name in PACKAGES:
        with ZipFile(output / f"{name}.{version}.nupkg") as package:
            metadata = ET.fromstring(package.read(f"{name}.nuspec")).find("{*}metadata")
        if metadata.findtext("{*}id") != name or metadata.findtext("{*}version") != version:
            raise SystemExit(f"Unexpected package identity for {name}")
        for dep in metadata.iterfind(".//{*}dependency"):
            if dep.get("id") in PACKAGES and dep.get("version") != version:
                raise SystemExit(f"{name} expected {dep.get('id')} {version}, got {dep.get('version')}")
        print(f"Verified {name} {version} and symbols")


if __name__ == "__main__":
    version = sys.argv[1] if len(sys.argv) > 1 else ET.parse(
        "BbQ.ChatWidgets/BbQ.ChatWidgets.csproj").findtext("PropertyGroup/Version")
    output = Path("nupkg")
    pack(version, output)
    verify(version, output)
