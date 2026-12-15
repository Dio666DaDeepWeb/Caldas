# Caldas 0.7.3 R1 Performance 2 · Windows x64

## English

Look for **R1 PERF 2** in the footer. For the 60 FPS test, use rendered FPS on F9, keep graphics and frame generation unchanged and repeat the same route for five minutes after the cache warms up. The comparator reports both earlier R1 builds when their logs are available.

Extract the full Windows ZIP to a new folder. Keep **Caldas.exe** beside **runtime**. Close the game and any earlier launcher first. The desktop app needs the .NET 8 Desktop Runtime x64, your VODKA 0.7.3 runtime libraries and your own game files. The target CPU is x86-64-v3. The cover and tile are loaded from your local installation.

- **Settings → Installation** detects the game folder and runtime libraries. Select them manually if needed. **Verify** checks the modules without starting gameplay.
- **Settings → Language** starts in English and remembers your selection. This also sets the F9 and pipeline language on the next launch.
- **Settings → In-game display** sets the F9 view, size and pipeline visibility. New profiles start in compact mode and use automatic worker selection. Old profiles keep their worker count and whether F9 was hidden. F9 cycles compact, full and hidden. The progress bar covers the current pipeline batch.
- **Settings → Prepare shaders** can warm the cache before playing. Fast translates shaders, Balanced also uses draw history and Full requests every available pipeline. The first run may take longer after this upgrade.
- **Graphics → Caldas optimizations → Batch graphics commands** is on by default. Turn it off to test only the effect of grouping consecutive updates. The other optimizations stay active. For the full comparison, use the original R1 and this build on the same route with the same settings. After closing the game, **Comparar-FPS.cmd** reads local logs with Python 3.10+.
- **Graphics** applies changes on the next launch. Default clears a picture override. Press F9 during play for the performance overlay.
- **Mods** imports native DLL and ASI plugins disabled. Enable an individual plugin and the master switch to use it. Only enable trusted files. They run with your Windows account permissions.
- **Saves** copies the detected profile on first use. Later imports show both dates and preserve a backup. Choose **Another folder → Browse** for a copy from another PC. Select the folder named **data**, **7952987A** or **saves**. New progress stays local. A computer without a local copy cannot retrieve saves remotely.
- **Ctrl + 1–5** switches pages. **Esc** returns home and **F5** refreshes the page.

## Português

Confirma **R1 PERF 2** no rodapé. Para testar os 60 FPS, acompanha os FPS renderizados no F9. Mantém os gráficos e a geração de fotogramas iguais e repete o mesmo percurso durante cinco minutos depois de a cache aquecer. O comparador inclui ambas as versões anteriores da R1 quando existem registos.

Extrai o ZIP completo para uma pasta nova. Mantém **Caldas.exe** ao lado de **runtime**. Fecha o jogo e o lançador anterior. Precisas do .NET 8 Desktop Runtime x64, das bibliotecas do VODKA 0.7.3, de um processador compatível com x86-64-v3 e dos teus ficheiros do jogo. A capa e o ícone são lidos da instalação local.

- Muda o idioma em **Settings → Language → Português**. Volta a inglês em **Definições → Idioma → English**. O F9 e a compilação seguem o idioma do lançador no próximo arranque. O idioma do jogo é independente.
- Em **Definições → Painéis no jogo**, escolhe a vista inicial, o tamanho do F9 e a visibilidade do progresso. F9 alterna entre compacto, completo e desligado. A barra indica o progresso do lote atual. Os perfis novos começam na vista compacta e com seleção automática de threads. Os anteriores mantêm o número de threads e a visibilidade inicial do F9.
- Em **Definições → Instalação**, confirma as pastas e escolhe **Verificar**. Para preparar a cache antes de jogar, escolhe **Preparar shaders**. O modo equilibrado usa o histórico de desenho. O modo completo pode demorar mais.
- **Gráficos → Otimizações Caldas → Agrupar comandos gráficos** vem ativo. Desliga esta opção para isolar o efeito do agrupamento. As restantes otimizações continuam ativas. Para comparar as duas versões, testa a R1 original e esta edição no mesmo percurso com as mesmas definições. Depois de fechar o jogo, abre **Comparar-FPS.cmd** para ler os registos locais com Python 3.10 ou superior.
- **Gráficos** guarda as opções para o próximo arranque. F9 muda a vista do painel de desempenho.
- **Mods** importa os plugins desativados. Ativa apenas ficheiros de confiança, tanto no interruptor individual como no geral.
- Em **Saves**, a primeira utilização copia o perfil detetado. Nas importações seguintes, confere as datas. Fica uma cópia de segurança do progresso anterior. Para uma cópia de outro PC, abre **Outra pasta → Escolher** e seleciona **data**, **7952987A** ou **saves**. Não há sincronização pela Internet.

## Storage / Dados

`%LOCALAPPDATA%\CaldasLauncher` holds the profile, backups, logs and plugins. The shared test cache is at `%LOCALAPPDATA%\CaldasTextureLab1\cache`. Backups do not expire. Keep these folders private. Do not run game or test sessions simultaneously.

As cópias de segurança não expiram. Controla o espaço livre e mantém as pastas pessoais privadas. Fecha o jogo antes de importar ou repor saves.

## Build and tests

Use the .NET 8 SDK and `dotnet publish Caldas.csproj -c Release -o bin/desktop` in the launcher directory. For the complete package see CALDAS.md. Run `Caldas.exe --selftest` in a disposable, writable test folder with the adjacent runtime. The test renders both languages, verifies launch options and exercises settings, plugins, restore and import using synthetic files. It cannot start the runtime.

Caldas desktop interface, 15 December 2026. GPL-3.0-or-later. Based on [VODKA 0.7.3](https://github.com/skuza-oss/vodka/releases/tag/v0.7.3). See LICENSE and the upstream credits.
