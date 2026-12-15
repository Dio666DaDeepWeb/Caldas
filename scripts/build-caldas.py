"""Build a separate Windows CLI distribution with remapped Rust paths. GPL-3.0-or-later."""
from pathlib import Path
import os
import shutil
import subprocess
import sys


def build():
    root = Path(__file__).resolve().parents[1]
    target = root / "target" / "caldas-build"
    out = root / "dist" / "Caldas-Preview1"
    if out.exists():
        raise FileExistsError("Move the previous distribution before building another one.")
    env = os.environ.copy()
    home = Path.home()
    paths = [(home,"/user"), (Path(env.get("CARGO_HOME", home / ".cargo")), "/cargo"),
             (Path(env.get("RUSTUP_HOME", home / ".rustup")), "/rustup"), (root,"/vodka")]
    flags = ["-C", "target-cpu=x86-64-v3"]
    flags += [f"--remap-path-prefix={src.resolve()}={dst}" for src,dst in paths]
    env.update(CARGO_ENCODED_RUSTFLAGS="\x1f".join(flags), CARGO_TARGET_DIR=str(target),
               VODKA_BUILD_ID="caldas-texture-01-1891845")
    subprocess.run(["cargo", "build", "--locked", "--release", "-p", "larp"],
                   env=env, cwd=root, check=True)
    binary = target / "release" / "vodka.exe"
    data = binary.read_bytes().lower()
    for path, _ in paths:
        for encoding in ("utf-8", "utf-16le"):
            for name in (str(path.resolve()), path.resolve().as_posix()):
                if name.encode(encoding).lower() in data:
                    sys.exit("Local build path in executable. Use a neutral build directory before sharing.")
    shaders = target / "release" / "shader-replace"
    if not shaders.exists():
        shaders = root / "target" / "shader-replace"
    if not any(shaders.glob("*.dxil")):
        sys.exit("No compiled shaders. Check DXC and the build output.")
    launcher = root / "caldas-launcher"
    subprocess.run(["dotnet", "publish", "Caldas.csproj", "-c", "Release", "-o",
                    str(target / "desktop")], cwd=launcher, check=True)
    stage(root, out, binary, shaders)
    shutil.copyfile(target / "desktop" / "Caldas.exe", out / "Caldas.exe")
    shutil.copyfile(launcher / "README.md", out / "Launcher.md")

def stage(root, out, binary, shaders):
    runtime = out / "runtime"
    runtime.mkdir(parents=True)
    shutil.copyfile(binary, runtime / "vodka.exe")
    for source in shaders.rglob("*"):
        if source.is_file() and source.suffix in (".dxil", ".views", ".interface") and ".vodka-build" not in source.parts:
            dest = runtime / "shader-replace" / source.relative_to(shaders)
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source, dest)
    for rel in ("LICENSE", "CALDAS.md", "scripts/texture-trial.py", "scripts/Testar-Caldas.cmd"):
        shutil.copyfile(root / rel, out / Path(rel).name)
    for label, rel in {
        "D3D12MA-LICENSE.txt":"crates/larp-gpu/d3d12ma/LICENSE.txt",
        "D3D12MA-NOTICES.txt":"crates/larp-gpu/d3d12ma/NOTICES.txt",
        "VI-Ultrawide-CREDITS.txt":"crates/larp-ultrawide/CREDITS.txt",
        "opus-COPYING.txt":"third-party/opus-1.5.2/COPYING",
        "libdeflate-COPYING.txt":"third-party/libdeflate-1.27/COPYING",
    }.items():
        (out / "licenses").mkdir(exist_ok=True)
        shutil.copyfile(root / rel, out / "licenses" / label)
    print("Local build complete. Keep the matching source and notices with any binary release.")


if __name__ == "__main__":
    build()
