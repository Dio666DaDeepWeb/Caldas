# Caldas 0.7.3 R1 Performance 2

Windows x64 launcher and experimental graphics runtime for GTA VI. Caldas combines a bilingual desktop interface with changes to texture allocation, shader caching and draw preparation. It is an independent fork of [VODKA 0.7.3](https://github.com/skuza-oss/vodka/releases/tag/v0.7.3) by skuza and contributors.

**Local performance test build** · [English and Portuguese guide](caldas-launcher/README.md) · [Test results and build instructions](CALDAS.md)

## F9 and pipeline progress

![Compact Caldas performance display](docs/caldas-073/f9-en.png)
![Caldas pipeline compilation](docs/caldas-073/pipelines-en.png)

These previews use simulated values. Press **F9** to cycle between compact, full and hidden. Rendered FPS appears first. When frame generation reports a separate output rate, it appears below. The bar under VRAM shows usage against the current budget. The pipeline counter covers the current batch. Change the startup view, F9 scale and pipeline progress under **Settings → In-game display**.

## Play

1. Install the .NET 8 Desktop Runtime for Windows x64. Keep your VODKA 0.7.3 runtime libraries available. This build targets x86-64-v3 CPUs and requires compatible Direct3D 12 hardware.
2. Extract **Caldas-0.7.3-R1-Performance-2-win64.zip** to a new folder. Close other launchers and start **Caldas.exe**. Keep the adjacent runtime folder intact.
3. Check **Settings → Installation**. Select your game and library folders if needed. Click **Verify** to check module loading, then **Play**. Optional shader preparation is under **Settings**. Expect a one-time shader rebuild on upgrade.
4. Use **Settings → Language → Português** to switch languages. New profiles start in English.

The cover and tile load from the game folder on your own PC. You supply your own game files. No game files, artwork from the game, saves, native mods or proprietary runtime libraries are bundled.

## Jogar

Extrai o ZIP para uma pasta nova. Fecha o lançador anterior, abre **Caldas.exe** e escolhe **Settings → Language → Português**. Confirma as pastas em **Definições → Instalação**. Precisas do .NET 8 Desktop Runtime x64, das bibliotecas locais do VODKA 0.7.3 e dos teus ficheiros do jogo.

Na primeira utilização, o Caldas procura o perfil do VODKA neste PC e copia o progresso. Para importar uma cópia trazida de outro computador, abre **Saves → Outra pasta → Escolher**. Confirma as datas antes de importar. Fica uma cópia de segurança do progresso anterior. Não há sincronização pela Internet.

Em **Definições → Painéis no jogo**, escolhe a vista inicial e o tamanho do F9. Podes ocultar o progresso da compilação sem desligar o F9. A percentagem refere-se ao lote atual. As imagens usam valores simulados.

![Resumo do F9](docs/caldas-073/f9-pt.png)
![Progresso da compilação](docs/caldas-073/pipelines-pt.png)

## Changes and measurements

- Reuse compatible texture heap gaps and cache recent allocation metadata per thread.
- Hash shader inputs in segments and reserve space for translated bytecode. Merge changed buffer ranges in place.
- Manage graphics, optional shader preparation, disabled-by-default native mods and save backups. The launcher uses a separate local profile and reports missing dependencies.

- Performance 2 groups adjacent constant reads by shader, reads current data at bind time, skips redundant first writes of zero into cleared buffers and spreads draw counters across worker threads. Logs now include overlapping CPU timings averaged over roughly five seconds. The comparator groups engine FPS samples by draw count and compares Performance 2 with both earlier R1 builds when available.
- Batch consecutive state updates during command translation, reuse object references and avoid repeated allocation and pipeline scans. The R1 pipeline scheduling policy is unchanged.
- Under **Graphics**, toggle **Batch graphics commands** for the next run. This switches only command grouping. To compare the entire build, run the original R1 on the same route with identical settings, then run this build with batching enabled. Open **Comparar-FPS.cmd** with Python 3.10+ installed to compare the latest qualifying logs.

The R1 Performance 2 test suite passed 1,168 Rust tests across five packages, with 44 ignored in the default run. The launcher self-test uses fixtures. Gameplay, FPS, total VRAM and image parity still need testing. Earlier allocator measurements in [CALDAS.md](CALDAS.md) apply to 0.7.1 only.

## Source and credits

Based on [skuza-oss/vodka at 8ae22b0](https://github.com/skuza-oss/vodka/tree/8ae22b02f19c15bf0da60a8f0d4fb076004e88f7). See the [upstream README](UPSTREAM.md), [changelog](CHANGELOG.md), [license](LICENSE) and third-party notices. Caldas changes are dated 15 December 2026. This is an unofficial community project. The upstream launcher sources are included for reference. Build the Caldas desktop release with `python -I scripts/build-caldas.py` after installing the [build prerequisites](CALDAS.md).
