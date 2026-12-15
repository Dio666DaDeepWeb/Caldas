"""Build a separate Windows desktop distribution with remapped Rust paths. GPL-3.0-or-later."""
from pathlib import Path
import os
import re
import shutil
import subprocess
import sys


def build():
    root = Path(__file__).resolve().parents[1]
    target = root / "target" / "caldas-build"
    out = root / "dist" / "Caldas-0.7.3-R1-Performance-2"
    if out.exists():
        raise FileExistsError("Move the previous distribution before building another one.")
    env = os.environ.copy()
    home = Path.home()
    paths = [(home,"/user"), (Path(env.get("CARGO_HOME", home / ".cargo")), "/cargo"),
             (Path(env.get("RUSTUP_HOME", home / ".rustup")), "/rustup"), (root,"/vodka")]
    flags = ["-C", "target-cpu=x86-64-v3"]
    flags += [f"--remap-path-prefix={src.resolve()}={dst}" for src,dst in paths]
    env.update(CARGO_ENCODED_RUSTFLAGS="\x1f".join(flags), CARGO_TARGET_DIR=str(target),
               LARP_OPUS_SRC="../../third-party/opus-1.5.2",
               VODKA_BUILD_ID="caldas-0.7.3-8ae22b0-r1-perf2")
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
    # Follow the v0.7.3 distribution allowlist. Exclude retired and stale binaries.
    rules = (root / "crates/larp-gpu/src/retired_shaders.rs").read_text(encoding="utf-8")
    retired = set(re.findall(r'"([0-9a-f]{16}\.(?:compute|pixel|vertex|mesh))"', rules))
    if not retired:
        raise ValueError("Check retired shader list before packaging")
    files = [Path("nvidia-od/191ecaed66eea3b1.compute.dxil")]
    for item in (root / "shaders/replace").iterdir():
        if item.suffix not in (".hlsl", ".views", ".interface", ".cbvs", ".srvs", ".tsrvs", ".tuavs") or item.stem in retired:
            continue
        files.append(Path(item.with_suffix(".dxil").name if item.suffix == ".hlsl" else item.name))
    for rel in files:
        dest = runtime / "shader-replace" / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(shaders / rel, dest)
    shutil.copyfile(root / "CHANGELOG.md", out / "UPSTREAM-CHANGELOG.md")
    for rel in ("LICENSE", "CALDAS.md", "scripts/texture-trial.py", "scripts/Testar-Caldas.cmd",
                "scripts/performance-report.py", "scripts/Comparar-FPS.cmd"):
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
    shutil.copytree(root / "caldas-launcher" / "licenses", out / "licenses" / "fast-bcpack")
    print("Local build complete. Keep the matching source and notices with any binary release.")


if __name__ == "__main__":
    build()
