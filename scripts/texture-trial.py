"""VODKA Caldas 0.7.3 R2. Local Windows A/B runner. GPL-3.0-or-later."""
import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import statistics
import subprocess
import sys


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def stats(text):
    # Keep one renderer mode and avoid mixing menus and loading screens.
    frames, memory, hits = [], [], 0
    ready = False
    changed = False
    render = None
    for line in text.splitlines():
        if "DLSS: feature made render=" in line:
            new = line.split("render=", 1)[1].split(" flags=")[0]
            changed |= ready and new != render
            ready, render = True, new
        if "settings " in line and "menu:" in line:
            changed = True
        if not ready:
            continue
        if m := re.search(r"host: ([0-9.]+) fps, .*?, (\d+) draws/frame", line):
            if int(m[2]) >= 3000:
                frames.append(float(m[1]))
        if m := re.search(r"card memory summary .*? card_mb=(\d+)", line):
            memory.append(int(m[1]))
        if m := re.search(r"texture_gap_hits=(\d+)", line):
            hits = max(hits, int(m[1]))
    return dict(render=render, changed=changed, n=len(frames), samples=len(memory),
                fps=statistics.median(frames) if frames else None,
                peak=max(memory, default=None), hits=hits)


def report(lab, reference="A"):
    results = []
    for mode in (reference, "B"):
        files = sorted((lab / mode).glob("*/result.json"))
        if not files:
            print(mode, "sem sessão concluída.")
            continue
        r = json.loads(files[-1].read_text(encoding="utf-8"))
        print(mode, files[-1].parent.name, "| FPS medianos", r["fps"],
              "| pico registado", r["peak"], "MB | amostras FPS", r["n"],
              "| reutilizações", r["hits"])
        results.append(r)
    if len(results) != 2:
        return
    a, b = results
    if (a["profile"] != b["profile"] or a["render"] != b["render"]
            or any(r["changed"] or r["n"] < 12 or r["samples"] < 3 or r["exit"] for r in results)):
        print("Comparação indisponível. Confirma o perfil, duração e saída normal do jogo.")
        return
    print(f"B menos {reference}   {b['fps']-a['fps']:+.1f} FPS   {b['peak']-a['peak']:+} MB")
    print("Amostras com pelo menos 3000 chamadas de desenho. Sem multiplicar pela geração de fotogramas.")
    print("Compara o mesmo percurso com a cache quente. Os registos não provam equivalência das cenas.")


def main():
    mode = sys.argv[1].upper() if len(sys.argv) > 1 else input(
        "O = VODKA instalado | B = Caldas | C = comparar O/B\n"
        "A = Caldas sem otimizações do alocador | R = comparar A/B | V = verificar sem jogar\nEscolha > ").strip().upper()
    if mode not in ("A", "B", "R", "V", "O", "C"):
        raise ValueError("Escolha inválida.")
    package = Path(__file__).resolve().parent
    lab = Path(os.environ["LOCALAPPDATA"]) / "CaldasTextureLab1"
    if mode in ("A", "B", "O") and subprocess.run(
        ["tasklist.exe", "/FI", "IMAGENAME eq vodka.exe", "/NH"],
        capture_output=True, check=True).stdout.lower().find(b"vodka.exe") >= 0:
        raise RuntimeError("Fecha o jogo antes do teste.")
    if mode in ("R","C"):
        report(lab, "O" if mode == "C" else "A")
        return
    cfg = json.loads((Path(os.environ["APPDATA"]) / "app.skuza.vodka" /
                      "launcher-config.json").read_text(encoding="utf-8-sig"))
    paths, options = cfg["paths"], cfg["launch"]
    installed = Path(paths["larpExe"]).parent
    game = Path(paths["gameDir"]) / "game_scarlett_master.exe"
    original = Path(paths["dataDir"]) / "7952987A"
    ini = original / "settings.ini"
    runtime = package / "runtime"
    fork = runtime / "vodka.exe"
    upstream = Path(paths["larpExe"])
    exe = upstream if mode == "O" else fork
    if mode == "O" and (upstream.name.lower() != "vodka.exe" or digest(upstream) == digest(fork)):
        raise ValueError("Seleciona o motor original no perfil do VODKA.")
    for item in (game, ini, exe, installed / "D3D12" / "D3D12Core.dll"):
        if not item.is_file():
            raise FileNotFoundError(item)
    if not (runtime / "shader-replace").is_dir():
        raise ValueError("Faltam os shaders compilados.")
    if not (paths["dataDir"] and game.is_absolute() and installed.is_absolute() and original.is_absolute()):
        raise ValueError("Este teste requer caminhos absolutos no lançador.")
    if options["console"] != "series-s" or options["resolution"] != "1920x1080" or options.get("ultrawide"):
        raise ValueError("Esta pré-visualização do teste requer o perfil Series S a 1080p.")
    if not re.search(r"(?mi)^\s*upscaler\s*=\s*dlss\s*$", ini.read_text(encoding="utf-8-sig")):
        raise ValueError("Este comparador requer DLSS no perfil do VODKA.")
    if any((original / name).is_symlink() for name in ("saves", "storage")):
        raise ValueError("Pasta de dados redirecionada.")
    # Both engines use the exact same replacement shaders and the same original saves.
    # Include both engine hashes in the trial identity. Stage them in distinct folders.
    files = sorted((runtime / "shader-replace").rglob("*"))
    replacements = [(str(f.relative_to(runtime)), digest(f)) for f in files if f.is_file()]
    saves = [(str(f.relative_to(original)), digest(f)) for f in sorted((original / "saves").rglob("*")) if f.is_file()]
    key = [digest(fork), digest(upstream) if upstream.is_file() else None, replacements, saves]
    deps = [installed / "D3D12" / "D3D12Core.dll", installed / "SDL3.dll"]
    fingerprint = hashlib.sha256(json.dumps([options, digest(ini), key, str(game),
        [digest(dep) for dep in deps if dep.is_file()]], sort_keys=True).encode()).hexdigest()
    role = "upstream" if mode == "O" else "caldas"
    binary = lab / "bin" / fingerprint[:16] / role
    binary.mkdir(parents=True, exist_ok=True)
    def stage(src, dst):
        if not dst.exists():
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(src, dst)
        if digest(src) != digest(dst):
            raise ValueError(f"Cópia diferente em {dst}. Usa uma pasta de teste nova.")
    stage(exe, binary / "vodka.exe")
    for dep in deps:
        if dep.is_file():
            stage(dep, binary / dep.relative_to(installed))
    run = lab / mode / datetime.datetime.now().strftime("%Y%m%d-%H%M%S-%f")
    data = run / "data" / "7952987A"
    data.mkdir(parents=True)
    cache = lab / ("cache-original" if mode == "O" else "cache")
    cache.mkdir(exist_ok=True)
    stage(ini, data / "settings.ini")
    if mode != "V":
        print("A primeira execução compila shaders numa cache separada. Repete o percurso com a cache quente.")
        print("O teste usa uma cópia local dos dados. O progresso fica separado do jogo principal.")
        for folder in ("saves", "storage"):
            if (original / folder).is_dir():
                shutil.copytree(original / folder, data / folder)
    env = {k:v for k,v in os.environ.items() if not k.upper().startswith("LARP_")}
    toggled = "0" if mode == "A" else "1"
    env.update(NO_COLOR="1", LARP_LOG="info", LARP_NO_MODS="1",
        LARP_DATA_DIR=str(data.parent), LARP_CACHE_DIR=str(cache),
        LARP_SHADER_REPLACE=str(runtime / "shader-replace"), LARP_GAME_DIR=str(game.parent),
        LARP_DLSS_PATH=str(installed / "dlss"), LARP_STREAMLINE_DIR=str(installed / "streamline"),
        LARP_FSR_PATH=str(installed / "fsr"), LARP_XESS_PATH=str(installed / "xess"),
        LARP_RESOLUTION=options["resolution"], LARP_RT="hardware", LARP_PERF_OVERLAY="1",
        LARP_SUBRENDER_WORKERS=str(options["subrenderWorkers"]),
        LARP_LAZY_PIPELINES=str(int(options["lazyPipelines"])),
        LARP_TEX_REUSE_GAPS=toggled, LARP_TEX_LOCAL_INFO=toggled)
    # The allocator A/B test keeps the same original scheduler on both sides.
    env.pop("CALDAS_PIPELINES", None)
    if mode == "O":
        del env["LARP_TEX_REUSE_GAPS"], env["LARP_TEX_LOCAL_INFO"]
    if options.get("dlssPreset") not in (None, "default"):
        env["LARP_DLSS_PRESET"] = options["dlssPreset"]
    if not options.get("asyncCompute"):
        env["LARP_ASYNC_COMPUTE"] = "0"
    if not options.get("allowTearing"):
        env["LARP_NO_TEARING"] = "1"
    if options.get("vsync"):
        env["LARP_VSYNC"] = "1"
    for option, name in (("mipBias","LARP_MIP_BIAS"), ("keptMipsMb","LARP_KEPT_MIPS_MB")):
        if options.get(option) is not None:
            env[name] = str(options[option])
    bindings = Path(paths.get("bindings") or game.parent / "bindings.ini")
    if bindings.is_file():
        stage(bindings, run / "bindings.ini")
        env["LARP_MNK_BINDINGS"] = str(run / "bindings.ini")
    args = [str(binary / "vodka.exe"), "run", str(game), "--console", options["console"]]
    for opt, arg in (("streamBudget", "--stream-budget"), ("cardBudget", "--card-budget")):
        if options.get(opt) is not None:
            args.extend([arg, str(options[opt])])
    if mode != "V":
        args.append("--execute")
        if options.get("skipIntro"):
            args.extend(["--", "-skipToIIS"])
    log = run / "runtime.log"
    if mode != "V":
        print("A medir", {"O":"VODKA instalado", "A":"Caldas de referência", "B":"Caldas"}[mode])
    print("Registo local em", log, flush=True)
    with log.open("xb") as out:
        rc = subprocess.run(args, cwd=binary, env=env, stdout=out, stderr=subprocess.STDOUT).returncode
    text = log.read_text(encoding="utf-8", errors="replace")
    if mode == "V":
        if rc or "not executing" not in text or re.search(r"[1-9]\d* missing", text):
            raise RuntimeError("Verificação incompleta. Consulta o registo.")
        print("Verificação de carregamento concluída. O jogo não foi iniciado.")
        return
    result = stats(text)
    flags = [line for line in text.splitlines()
             if "(LARP_TEX_LOCAL_INFO)" in line or "(LARP_TEX_REUSE_GAPS)" in line]
    expected = "on=true" if mode == "B" else "on=false"
    if mode != "O" and (len(flags) != 2 or not all(expected in line for line in flags)):
        print("O registo não confirmou as duas opções. Comparação desativada.")
        result["changed"] = True
    result.update(profile=fingerprint, exit=rc)
    (run / "result.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    report(lab, "O" if mode=="O" else "A")
    if rc:
        raise RuntimeError(f"O jogo saiu com código {rc}. Consulta o registo.")


if __name__ == "__main__":
    main()
