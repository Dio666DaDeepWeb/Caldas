# Caldas

Windows x64 launcher and experimental graphics runtime for GTA VI. Caldas combines a bilingual desktop interface with changes to texture allocation, shader caching and draw preparation. It is an independent fork of [VODKA 0.7.1](https://github.com/skuza-oss/vodka/releases/tag/v0.7.1) by skuza and contributors.

**[Download the Windows build](https://github.com/Dio666DaDeepWeb/Caldas/releases/tag/v0.7.1-r1)** · [English and Portuguese guide](caldas-launcher/README.md) · [Test results and build instructions](CALDAS.md)

## Play

1. Install the .NET 8 Desktop Runtime for Windows x64. Keep your VODKA 0.7.1 runtime libraries available. This build targets x86-64-v3 CPUs and requires compatible Direct3D 12 hardware.
2. Extract **Caldas-0.7.1-win64.zip** to a new folder. Close other launchers and start **Caldas.exe**. Keep the adjacent runtime folder intact.
3. Check **Settings → Installation**. Select your game and library folders if needed. Click **Verify** to check module loading, then **Play**. Optional shader preparation is under **Settings**. Expect a one-time shader rebuild on upgrade.
4. Use **Settings → Language → Português** to switch languages. New profiles start in English.

The cover and tile load from the game folder on your own PC. You supply your own game files. No game files, artwork from the game, saves, native mods or proprietary runtime libraries are bundled.

## Jogar

Extrai o ZIP para uma pasta nova. Fecha o lançador anterior, abre **Caldas.exe** e escolhe **Settings → Language → Português**. Confirma as pastas em **Definições → Instalação**. Precisas do .NET 8 Desktop Runtime x64, das bibliotecas locais do VODKA 0.7.1 e dos teus ficheiros do jogo.

Na primeira utilização, o Caldas procura o perfil do VODKA neste PC e copia o progresso. Para importar uma cópia trazida de outro computador, abre **Saves → Outra pasta → Escolher**. Confirma as datas antes de importar. Fica uma cópia de segurança do progresso anterior. Não há sincronização pela Internet.

## Changes and measurements

- Reuse compatible texture heap gaps and cache recent allocation metadata per thread.
- Hash shader inputs in segments and reserve space for translated bytecode. Merge changed buffer ranges in place.
- Manage graphics, optional shader preparation, disabled-by-default native mods and save backups. The launcher uses a separate local profile and reports missing dependencies.

On one RTX 5060, a synthetic eight-seed workload averaged 250.88 MiB of reserved texture blocks with the allocator changes and 256.09 MiB without them. The peak was 320 MiB in both cases. This measures a small part of the runtime. In-game FPS, total VRAM and image parity remain unverified. See [the test methodology](CALDAS.md) before comparing results.

## Source and credits

Based on [skuza-oss/vodka at 0585b40](https://github.com/skuza-oss/vodka/tree/0585b4086b34ce767e0e2e16274ddab240ceba9a). See the [upstream README](UPSTREAM.md), [changelog](CHANGELOG.md), [license](LICENSE) and third-party notices. Caldas changes are dated 14 December 2026. This is an unofficial community project. The upstream launcher sources are included for reference. Build the Caldas desktop release with `python -I scripts/build-caldas.py` after installing the [build prerequisites](CALDAS.md).
