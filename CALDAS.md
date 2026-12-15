# Caldas 0.8.1

Versão comunitária independente baseada no [VODKA 0.7.5 de skuza e colaboradores](https://github.com/skuza-oss/vodka/tree/926b76cb0a931daeb6f8bf04cd99907f4ff2f1cf). Alterações de 15 de dezembro de 2026. Licença GPL-3.0-or-later. Os créditos originais estão em UPSTREAM.md e nos avisos das dependências.

O pacote inclui o lançador Caldas, o motor e os shaders de substituição compilados a partir do código do projeto. O utilizador fornece o jogo e as bibliotecas proprietárias. A primeira utilização pode renovar a cache de shaders. Não é preciso apagá-la. Consulta Launcher.md no pacote ou caldas-launcher/README.md no código-fonte.

## Teste local 0.8.1

A 0.8.1 mantém o processamento gráfico da 0.8.0 e atualiza o lançador, o F9, o F10 e o painel de compilação. O ecrã inicial usa a capa da instalação local. A opção **Definições → Capa noturna do Caldas** permite trocar para a cidade ilustrada. O comparador de FPS também reconhece a 0.8.0.

O lançador usa uma pasta de executáveis própria e mantém o perfil e a cache das versões anteriores. A janela mostra 0.8.1 no rodapé. O valor fixo de oito threads dos perfis anteriores passa para o modo automático. O motor escolhe o número de threads de gravação em função dos processadores lógicos disponíveis. Para comparar os motores com a mesma contagem, podes fixar oito em **Gráficos → Otimizações Caldas**. A preferência do lançador anterior fica intacta. O F9 separa os FPS do motor da taxa de saída com geração de fotogramas quando disponível.

A série 0.8 combina a gravação direta dos comandos e a cache de recursos do VODKA 0.7.5 com o agrupamento de comandos, a reutilização de referências e a preparação de constantes do Caldas Performance 2. O motor determina na criação de cada pipeline se é preciso consultar listas de recursos e atualizar as caches de SRV e CBV. A preparação de submissões pequenas usa espaço local e guarda as referências durante a operação. O processamento de listas maiores preserva a ordem dos comandos. O motor usa também as alterações da base para distribuir as fases de iluminação, processar texturas em movimento e atualizar as estruturas de ray tracing.

O lançador usa tradução direta por predefinição. O agrupamento opcional de comandos continua disponível em **Gráficos**. Nos testes sintéticos da 0.8.0 com o novo tradutor, a mediana de sete medições de 480 mil atualizações foi de 3,82 ms sem agrupamento e 4,08 ms com agrupamento. A preparação de constantes em bloco continua ativa nos dois modos. Para 200 mil conjuntos de 16 valores, a mediana foi de 7,21 ms em bloco e 13,51 ms por leitura individual. Estes testes medem operações isoladas. O desempenho durante o jogo depende da carga de cada cena.

O Caldas mantém a política de arranque da R1 com **Compilação a pedido** desligada. As pipelines desconhecidas ainda podem causar pausas ao visitar uma zona nova. O F9 e a barra de compilação continuam disponíveis em português e inglês.

### Como comparar

Mantém as opções de imagem, densidades, geração de fotogramas e limite de FPS iguais às da Performance 2. Usa o mesmo save e a mesma câmara. Depois de a cache aquecer, repete o percurso durante cinco minutos. Para comparar as imagens, escolhe a mesma posição, hora do dia e condições meteorológicas. Não atives o Frame Warp nem a correção de chuva durante esta comparação. A meta é atingir 60 FPS renderizados, aproximadamente 16,67 ms por fotograma.

Fecha o jogo e abre **Comparar-FPS.cmd** com Python 3.10 ou superior. A ferramenta lê os registos locais mais recentes com amostras de pelo menos 3000 desenhos por fotograma. Esta seleção é uma aproximação à jogabilidade. A média dos intervalos completos após a inicialização do DLSS usa o total de fotogramas dividido pelo tempo total. A mediana usa as amostras do motor. Ambas excluem o multiplicador de geração. O pico de VRAM é o maior valor registado após iniciar o DLSS. Os tempos de CPU podem sobrepor-se. A duração da sessão influencia o número de pausas.

A bateria de sete módulos Rust passou 1664 testes, com 51 ignorados na execução padrão. Os cinco testes do comparador passaram. O autoteste do lançador usa ficheiros fictícios. Os testes técnicos não medem FPS nem confirmam a equivalência visual em jogo.

## Histórico de laboratório da versão 0.7.1 R1

Teste sintético na GeForce RTX 5060 de 8 GB. A e B usaram o mesmo código C++ e os mesmos descritores. A desativou as duas alterações de alocação. B ativou ambas. Cada execução criou recursos Direct3D 12 sem desenhar uma cena.

| Métrica | A | B |
|---|---:|---:|
| Blocos reservados com 64 MiB vivos num caso fragmentado | 80 MiB | 64 MiB |
| Espaço médio dos blocos na sequência mista | 256,09 MiB | 250,88 MiB |
| Maior pico nas sequências mistas | 320 MiB | 320 MiB |
| Tempo médio por sequência de 8192 substituições | 84,95 ms | 77,15 ms |
| Mediana por consulta repetida de tamanho e alinhamento | 23,58 ns | 7,46 ns |

O espaço médio reservado desceu 2,0% e o tempo médio das sequências desceu 9,2%. O pico máximo ficou igual. Estes resultados medem uma parte do renderizador. Ainda faltam medições comparáveis de FPS, de VRAM total e da qualidade visual dentro do jogo.

A corrida de 0.7.1 R1 está em docs/texture-trial/rtx5060-071.txt. Foram usadas oito sementes, 192 posições de textura e uma leitura dos blocos a cada 32 substituições. As sementes alternam a ordem A/B. Para as consultas foram usadas 12 rondas de um milhão. A verificação concorrente comparou 16 384 respostas com o dispositivo. Os outros três ficheiros da pasta são históricos, da Preview 1. Os testes Rust da linha de comandos, núcleo, gráficos e pipeline passaram em 895 casos, com 36 ignorados. A compilação local usou Rust 1.100.0 e MSVC 14.44. A versão indicada pelo projeto de origem é Rust 1.98.1.

## O que mudou

- A consulta da cache de shaders calcula a chave por partes, preservando a sequência de bytes da versão 2. A serialização reserva espaço para o bytecode e metadados. O identificador da compilação da cache pode mudar quando muda o código.
- A preparação dos comandos de desenho junta intervalos no vetor original. Os testes verificam a equivalência das chaves e dos intervalos resultantes.
- O lançador deteta o perfil do utilizador atual, permite importar uma pasta de outro PC e prepara shaders em três modos. As cópias de segurança ficam apenas no PC.

- `crates/larp-gpu/d3d12ma/shim.cpp` mantém 64 respostas recentes por thread. Confirma o alocador e o descritor completo antes de reutilizar uma resposta. As falhas continuam a passar pela cache partilhada e pelo controlador.
- Antes de criar outro bloco, uma textura grande pode ocupar espaço disponível na classe de tamanho imediatamente inferior. A procura adicional aplica-se a blocos compactos ou sob pressão de memória. Só são elegíveis texturas com alinhamento de 64 KiB em grupos compatíveis. Não entram alvos de renderização, profundidade, MSAA nem as pequenas texturas de 4 KiB. Se não houver espaço, mantém-se o caminho habitual de criação.
- `crates/larp-gpu/src/texheap.rs` e `cardmem.rs` expõem dois controlos independentes e o contador acumulado `texture_gap_hits` no registo. Uma reutilização pode evitar uma alocação momentânea. O contador não mede bytes poupados.
- Os riscos a verificar são a fragmentação em sessões longas, o custo da procura extra quando não há espaço compatível e falhas específicas de outros controladores. A carga sintética não cobre transferências nem a apresentação de imagens no jogo.

## Teste local com VODKA já instalado

No Windows, a pasta de teste contém `Testar-Caldas.cmd`, `texture-trial.py` e `runtime`. O comparador requer Python 3.10 ou superior, o perfil principal VODKA com Series S, 1920×1080 e DLSS, os runtimes do VODKA e uma cópia própria do jogo. A pasta só com o código-fonte requer compilação primeiro.

1. Fecha o jogo. Abre `Testar-Caldas.cmd`. A opção **V** verifica a ligação dos módulos sem executar o jogo. **O** usa o motor da instalação VODKA com os mesmos shaders de substituição do teste e uma cache separada. **B** inicia o Caldas. **C** compara O com B. **A** inicia o mesmo binário com as duas alterações desligadas. **R** compara as últimas sessões A e B.
2. Deixa a cache de teste aquecer. Repete o mesmo percurso na cidade com o mesmo save e câmara durante cerca de cinco minutos. Para reduzir a influência da ordem, faz uma segunda comparação pela ordem inversa. Mantém as definições e a geração de fotogramas iguais. Fecha o jogo normalmente entre sessões.
3. Usa F9 para conferir a resolução interna e os tempos de fotograma. Compara também capturas paradas no mesmo ponto. Procura texturas ausentes, cintilação e diferenças de detalhe. Uma sessão longa ajuda a detetar retenção de memória.
4. As sessões ficam em `%LOCALAPPDATA%\CaldasTextureLab1`. Cada arranque A/B copia o perfil e os saves locais. O progresso do teste fica separado. A cache de teste é partilhada entre A e B. O usa uma pasta independente. Cada cache pode ocupar vários GB. Os mods ficam desligados no teste. O comparador lê parte das opções do lançador e destina-se a comparar A e B entre si. Não substitui o lançador normal.

A mediana usa amostras de FPS reportados pelo motor com pelo menos 3000 chamadas de desenho por fotograma. Não se aplica o multiplicador de geração. A VRAM corresponde ao maior `card_mb` registado depois de iniciar DLSS. Os picos entre leituras podem escapar. Não partilhes o diretório de testes, os registos completos ou os saves. Para reportar um resultado basta indicar hardware, controlador, percurso, opções, duração e estatísticas agregadas.

## Reprodução e distribuição

Em Windows x64 usa as ferramentas de compilação indicadas em UPSTREAM.md, incluindo DXC e Visual Studio com C++, e instala o SDK .NET 8 e Python 3.10+. Na raiz do código, executa estes comandos numa consola de desenvolvimento x64.

```powershell
cargo test --locked -p larp-core -p larp-gpu -p larp-pipeline -p larp -p larp-formats -p larp-game -p larp-shader --lib --bins -- --test-threads=1
cargo test --locked --config profile.test.package.larp-gpu.opt-level=3 -p larp-gpu --lib caldas_packet_benchmark -- --ignored --nocapture --test-threads=1
cargo test --locked --config profile.test.package.larp-gpu.opt-level=3 -p larp-gpu --lib caldas_words_benchmark -- --ignored --nocapture --test-threads=1
python -I scripts/tests/test_caldas_report.py
cl /nologo /std:c++17 /EHsc /O2 /MD /D_DISABLE_CONSTEXPR_MUTEX_CONSTRUCTOR /DNDEBUG scripts\tests\texture-bench.cpp crates\larp-gpu\d3d12ma\D3D12MemAlloc.cpp /Fe:bench.exe /link d3d12.lib dxgi.lib dxguid.lib
.\bench.exe
python -I scripts\build-caldas.py
```

O último comando cria uma distribuição de teste em `dist/Caldas-0.8.1`. Usa a opção de remapeamento de caminhos do Rust e recusa um executável que contenha os caminhos locais verificados. Inspeciona o conteúdo final antes de o partilhares. O compilador pode gravar caminhos de outras dependências. A compilação local de desenvolvimento usou `cargo build --offline --locked --release -p larp` com remapeamento de caminhos e alvo x86-64-v3 e `VODKA_BUILD_ID=caldas-0.8.1`.

Para isolar regressões no runtime, define `LARP_TEX_LOCAL_INFO=0` ou `LARP_TEX_REUSE_GAPS=0` antes de o iniciar diretamente. Os dois valores a zero repõem a política anterior. O comparador configura ambos automaticamente.

Mantém os avisos de autoria e licença. Ao distribuir uma compilação, disponibiliza no mesmo local e sem custo adicional o código-fonte completo correspondente àquela compilação, incluindo scripts e shaders. Consulta a [GPLv3, secção 6](LICENSE). Este projeto não é uma versão oficial de VODKA nem do fabricante do jogo.
