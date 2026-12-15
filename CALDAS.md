# VODKA Caldas · Texture Preview 1

Experiência comunitária independente sobre o [VODKA de skuza](https://github.com/skuza-oss/vodka/tree/18918459d5c196a6a7704b281de2ac7b06334567). Alterações de 14 de dezembro de 2026 no alocador de texturas Direct3D 12. Licença GPL-3.0-or-later. Os créditos do projeto de origem estão no README e nos avisos das dependências.

Esta versão modifica a camada de compatibilidade. Não inclui o jogo, saves, caches, runtimes proprietários ou um instalador. Os dois caminhos experimentais estão ligados por defeito. A resolução, os níveis das texturas, a geometria, as opções DLSS e os shaders de origem mantêm-se.

## Resultados de laboratório

Teste sintético na GeForce RTX 5060 de 8 GB com i5-12400F, Windows x64, controlador 621.14. A e B usaram o mesmo código C++ e os mesmos descritores. A desativou as duas alterações. B ativou ambas. Cada execução criou recursos Direct3D 12 reais sem desenhar uma cena.

| Métrica | A | B |
|---|---:|---:|
| Blocos reservados com 64 MiB vivos num caso fragmentado | 80 MiB | 64 MiB |
| Espaço médio dos blocos na sequência mista | 256,09 MiB | 250,88 MiB |
| Maior pico observado nas sequências mistas | 320 MiB | 320 MiB |
| Tempo médio por sequência de 8192 substituições | 155,72 ms | 141,40 ms |
| Mediana por consulta repetida de tamanho e alinhamento | 37,61 ns | 14,45 ns |

Na sequência mista houve uma redução média de 2,0% no espaço reservado pelo alocador e de 9,2% no tempo decorrido. O pico ficou igual em cinco das oito sequências distintas. Estes números medem uma parte do renderizador. Ainda faltam medições dos FPS, da VRAM total e da qualidade visual dentro do jogo.

Foram feitas três corridas, com oito sementes por corrida, 192 posições de textura e uma leitura dos blocos a cada 32 substituições. As sementes alternam a ordem A/B. Os tempos incluem o custo do controlador e variam com a carga do PC. Para as consultas foram usadas 12 rondas de um milhão por corrida. A verificação concorrente comparou 16 384 respostas com o dispositivo por corrida. Os resultados brutos estão em `docs/texture-trial/`. O teste Rust do módulo gráfico terminou com 562 testes aprovados e 19 ignorados. Os testes foram feitos com Rust 1.100.0 e MSVC 14.44. O projeto de origem fixa o Rust 1.98.1.

## O que mudou

- `crates/larp-gpu/d3d12ma/shim.cpp` mantém 64 respostas recentes por thread. Confirma o alocador e o descritor completo antes de reutilizar uma resposta. As falhas continuam a passar pela cache partilhada e pelo controlador.
- Antes de criar outro bloco, uma textura grande pode ocupar espaço disponível na classe de tamanho imediatamente inferior. A procura adicional aplica-se a blocos compactos ou sob pressão de memória. Só são elegíveis texturas com alinhamento de 64 KiB em grupos compatíveis. Não entram alvos de renderização, profundidade, MSAA nem as pequenas texturas de 4 KiB. Se não houver espaço, mantém-se o caminho habitual de criação.
- `crates/larp-gpu/src/texheap.rs` e `cardmem.rs` expõem dois controlos independentes e o contador acumulado `texture_gap_hits` no registo. Uma reutilização pode evitar uma alocação momentânea. O contador não mede bytes poupados.
- Os riscos a verificar são a fragmentação em sessões longas, o custo da procura extra quando não há espaço compatível e falhas específicas de outros controladores. A carga sintética não cobre transferências nem a apresentação de imagens no jogo.

## Teste local com VODKA já instalado

No Windows, a pasta de teste contém `Testar-Caldas.cmd`, `texture-trial.py` e `runtime`. O comparador requer Python 3.10 ou superior, o perfil principal VODKA com Series S, 1920×1080 e DLSS, os runtimes do VODKA e uma cópia própria do jogo. A pasta só com o código-fonte requer compilação primeiro.

1. Fecha o VODKA. Abre `Testar-Caldas.cmd`. A opção **V** verifica a ligação dos módulos sem executar o jogo. **B** inicia o novo alocador. **A** inicia o mesmo binário com as duas alterações desligadas. **R** compara as últimas sessões A e B.
2. Deixa a cache de teste aquecer. Repete o mesmo percurso na cidade com o mesmo save e câmara durante cerca de cinco minutos. Para reduzir a influência da ordem, faz uma segunda comparação pela ordem inversa. Mantém as definições e a geração de fotogramas iguais. Fecha o jogo normalmente entre sessões.
3. Usa F9 para conferir a resolução interna e os tempos de fotograma. Compara também capturas paradas no mesmo ponto. Procura texturas ausentes, cintilação e diferenças de detalhe. Uma sessão longa ajuda a detetar retenção de memória.
4. As sessões ficam em `%LOCALAPPDATA%\CaldasTextureLab1`. Cada arranque A/B copia o perfil e os saves locais. O progresso do teste fica separado. A cache de teste é partilhada entre A e B e pode ocupar vários GB. Os mods ficam desligados no teste. O comparador lê parte das opções do lançador e destina-se a comparar A e B entre si. Não substitui o lançador normal.

A mediana usa amostras de FPS reportados pelo motor com pelo menos 3000 chamadas de desenho por fotograma. Não se aplica o multiplicador de geração. A VRAM corresponde ao maior `card_mb` registado depois de iniciar DLSS. Os picos entre leituras podem escapar. Não partilhes o diretório de testes, os registos completos ou os saves. Para reportar um resultado basta indicar hardware, controlador, percurso, opções, duração e estatísticas agregadas.

## Reprodução e distribuição

Em Windows x64 usa as ferramentas de compilação indicadas no [README](README.md), incluindo DXC e Visual Studio com C++. Na raiz do código, executa estes comandos numa consola de desenvolvimento x64.

```powershell
cargo test --locked -p larp-gpu --lib -- --test-threads=1
cl /nologo /std:c++17 /EHsc /O2 /MD /D_DISABLE_CONSTEXPR_MUTEX_CONSTRUCTOR /DNDEBUG scripts\tests\texture-bench.cpp crates\larp-gpu\d3d12ma\D3D12MemAlloc.cpp /Fe:bench.exe /link d3d12.lib dxgi.lib dxguid.lib
.\bench.exe
python -I scripts\build-caldas.py
```

O último comando cria uma distribuição de teste em `dist/Caldas-Preview1`. Usa a opção de remapeamento de caminhos do Rust e recusa um executável que contenha os caminhos locais verificados. Inspeciona o conteúdo final antes de o partilhares. O compilador pode gravar caminhos de outras dependências. A compilação local de desenvolvimento usou `cargo build --offline --locked --release -p larp` com `RUSTFLAGS=-C target-cpu=x86-64-v3` e `VODKA_BUILD_ID=caldas-texture-01-1891845`.

Para isolar regressões no runtime, define `LARP_TEX_LOCAL_INFO=0` ou `LARP_TEX_REUSE_GAPS=0` antes de o iniciar diretamente. Os dois valores a zero repõem a política anterior. O comparador configura ambos automaticamente.

Mantém os avisos de autoria e licença. Ao distribuir uma compilação, disponibiliza no mesmo local e sem custo adicional o código-fonte completo correspondente àquela compilação, incluindo scripts e shaders. Consulta a [GPLv3, secção 6](LICENSE). O patch isolado destina-se a revisão. Este projeto não é uma versão oficial de VODKA nem do fabricante do jogo.
