# Snoop View 2.0 — Etapas 01, 02, 03 e 04

Redesenho completo da interface (glassmorphism premium / HUD) mantendo o contrato de dados e as cinco telas.
A Etapa 01 foi 100% `www\index.html` (CSS + módulo `SV2`). A Etapa 02 estendeu o `App.cs` com sensores novos e ligou cada cartão a uma ficha de detalhes ao vivo. A Etapa 03 transformou a aba Detalhes em uma central técnica com histórico real, estatísticas por intervalo e seleção de séries. A Etapa 04 transformou a aba Sistema em uma central de inventário do computador e de processos, somente leitura.

## Identidade

| token | valor | uso |
|---|---|---|
| fundo | `#04070f` | base; brilho azul profundo no topo (`aurora`) |
| vidro | `rgba(10,20,38,.58)` + `blur(6px) saturate(115%)` | cartões e tiles |
| borda | `rgba(160,200,255,.12)` → realce no topo | separação sem peso |
| primária | `#22d3ee` (ciano) | CPU, seleção, navegação ativa |
| GPU | `#4f8bff` (azul) | anel, gráfico e acento da GPU |
| ok / atenção / crítico | `#2ee6a8` / `#fbbf24` / `#ff6b6b` | pontos, barras, alertas |
| secundária | `#a78bfa` (roxo) | contador de colunas, destaque de teclas |
| raio | 18 px (cartões), 12–13 px (chips), 99 px (pílulas) | |
| tipografia | `Segoe UI Variable Display` → `Segoe UI` → `Roboto` | títulos, números e rótulos |
| números | 30 px (anel), 25–28 px (taxas), `tabular-nums` | leitura à distância |

## Componentes reutilizáveis

Todos vivem no `<style id="glass2">`, organizados por componente, e são usados nas cinco telas.

| componente | classe / elemento | onde |
|---|---|---|
| GlassCard | `.card` | todas as telas |
| SensorCard | `.card` + `.head` + `.body` | painel, sistema |
| CircularGauge | `.ring` / `.gauge` (SVG) | CPU, GPU, memória |
| ProgressIndicator | `.bar` / `.bar i` | disco, potência, memória |
| LiveChart | `canvas.spark` | rede, GPU, disco, detalhes |
| TemperatureIndicator | `.temp` + `.tpw` | CPU, GPU, memória |
| StatusBadge | `.st[data-st]` (pontos) e `.tag` (chips) | cartões e cabeçalhos |
| AlertNotification | `#alerts .alert` | global, canto superior direito |
| HardwareHeader | `header` (marca, host, uptime, status, relógio) | topo |
| MetricDisplay | `.rate`, `.big`, `.kv` | rede, máquina, processos |
| NavigationBar | `#views` (pílula com indicador ativo) | topo |
| EmptyState | `.empty` | processos sem atividade |
| LoadingState | `#splash` e `.spin` | abertura e tela offline |
| MicroIndicator | `.micro` | linha condensada no rodapé de cada cartão |
| CardDetail | `#detail`, `.dsec`, `.drow2`, `.dcoregrid` | ficha aberta ao tocar no cartão |
| InlineExpand | `.morebtn`, `.more`, `.mrow` | expansão sem sair do painel |
| DetailChart | `canvas.dspark` | histórico de 90 s na ficha |
| TechnicalCenter | `#v2.tec`, `.tecbar`, `.tecwrap` | aba Detalhes (Etapa 03) |
| RangePicker | `.tecranges` + `data-r` | 1 min / 5 min / 15 min / 1 h / 24 h |
| SeriesSelector | `.tecrow` + `data-s` | liga/desliga cada série do gráfico |
| HistoryChart | `.teccard canvas` | small multiples com eixo real do intervalo |
| LiveStatRow | `.tecrow`, `.teval`, `.testats` | atual, mínimo, máximo, média, sensor e unidade |
| SystemHeader | `.sysos`, `.sysomet` | aba Sistema (Etapa 04) |
| HardwareInventory | `.syshard`, `.syshwsection`, `.syshwrow` | inventário agrupado por componente |
| ProcessTable | `.sysptable`, `.sysphead`, `.sysprow` | processos, com ordenação e destaque dos maiores consumidores |
| ProcessFilter | `.syssearch`, `.sysfilters`, `data-pf` | busca por nome/PID e filtros de sessão |
| ReadOnlyBadge | `.sysprocfoot` | confirma que nenhum processo é encerrado |

## Comportamento

- **Alertas**: limites de CPU 88 °C, GPU 90 °C, RAM 93 %, disco 96 % e disco 60 °C; aviso em 78/80/85/90/50. Máximo de 2 avisos simultâneos, saída automática em 7 s, aviso de normalização após 8 amostras boas.
- **Modo descanso**: botão de lua no cabeçalho (ou 15 min sem toque no painel) troca a tela por relógio grande + CPU/GPU/RAM. Qualquer toque volta. O painel só entra sozinho quando o painel está visível.
- **Tela cheia**: botão no cabeçalho ou tecla `F`; `Esc` sai. O ícone muda de estado.
- **Modo leve**: se o navegador ficar abaixo de 28 fps por 4 janelas (depois dos primeiros 9 s), `body.lite` remove o desfoque e sobe a opacidade — garante fluidez em GPUs fracas sem perder o layout.
- **Sem conexão**: tela opaca com ícone, mensagem e indicador girando; a última leitura continua congelada por baixo.

## Etapa 02 — painel de monitoramento

Cada cartão do painel reúne o essencial e abre uma ficha completa ao ser tocado. Os indicadores continuam atualizando a cada segundo, mesmo com a ficha aberta.

| cartão | no painel | na expansão / ficha |
|---|---|---|
| Processador | uso total, clock atual, faixa mín–máx, maior temperatura, watts e volts | 16 threads com carga e clock, modelo, núcleos/threads, clock base, temperatura e máxima da sessão, fonte dos sensores, histórico |
| Placa de vídeo | uso, temperatura, hotspot, VRAM usada/total, clock e watts | núcleo, hotspot, memória (quando existe), VRAM livre, clocks de núcleo/memória, ventoinha em rpm e duty, volts, histórico |
| Memória | total, uso, livre, percentual, tipo/velocidade, cache e commit | limite de commit, slots usados, pentes (slot, fornecedor, capacidade, tipo e velocidade), histórico |
| Rede | taxas atuais, ping, perda, interface, tráfego acumulado | picos observados, gateway, link, IP/MAC, janela do ping, histórico |
| Armazenamento | todos os discos escolhidos, uso, temperatura e saúde | modelo, mídia/barramento, capacidade, livre, leitura/escrita, SMART, vida/desgaste, horas ligado, dados lidos/escritos, serial e erros |

- **Seleção de discos**: o Estúdio agora combina discos. `diskSel` aceita `"*"`, um id (`"C:"`) ou uma lista (`"C:,E:"`); o formato antigo continua válido e o painel mostra todos por padrão.
- **Sem inventar sensor**: GPU sem sensor de memória mostra `—`; ventoinha parada mostra `0 rpm`; HDD sem desgaste mostra saúde e horas, não `0%`.
- **Rede honesta**: não há teste de velocidade externo. O ping vai ao gateway local a cada 4 s; a perda só aparece depois de 3 amostras. Os picos são da sessão atual.
- **Máximas**: temperatura e clock máximos são da sessão do app (zeram ao reiniciar), não médias históricas.
- **Fallback**: se o PDH não entregar os clocks por núcleo, o app usa os clocks do LibreHardwareMonitor; sem LHM, os campos ficam `—`.

## Etapa 03 — central técnica

A aba Detalhes agora é organizada em seis categorias: **CPU, GPU, RAM, Armazenamento, Rede e Sensores**. Cada categoria mantém o valor atual, o gráfico histórico, mínimo, máximo, média, identificação do sensor, unidade e a hora da última leitura.

| categoria | séries históricas |
|---|---|
| CPU | uso total, clock, temperatura, potência, voltagem |
| GPU | uso, temperatura, hotspot, temperatura da VRAM, clock do núcleo, clock da memória, potência, voltagem, ventoinha em % e rpm, VRAM usada |
| RAM | uso, usada, livre, cache, commit |
| Armazenamento | leitura, escrita, ocupação máxima dos volumes, temperatura máxima |
| Rede | download, upload, ping do gateway, perda |
| Sensores | as mesmas grandezas físicas, reunidas para identificação das sondas |

- **Intervalos**: 1 min, 5 min, 15 min, 1 h e 24 h. O backend guarda uma amostra por segundo em memória e mantém 24 h; o botão 24 h só habilita quando a cobertura chega a 23 h 59 min. Antes disso ele mostra quanto falta.
- **Dados reais**: os gráficos usam exclusivamente os pontos de `/api/history`; não há ruído, interpolação inventada ou valores aleatórios. Quando não há amostra, a série aparece como “sem dados neste intervalo”.
- **Seleção**: tocar em um indicador liga/desliga a série no gráfico. A seleção é por categoria, começa com três séries e nunca fica vazia. A ordem dos cartões segue a ordem de seleção.
- **Estatísticas**: mínimo, máximo e média são calculados no intervalo escolhido, sobre as amostras reais; não são as máximas da sessão da Etapa 02.
- **Amostragem**: o backend grava 1 s; para 1 h e 24 h o endpoint reduz os pontos por média de balde (6 s e 60 s respectivamente no teste), mantendo o formato `[timestamp, valor]` e o eixo de tempo real.
- **Última leitura**: vem de `/api/live.ts` (novo campo aditivo) com fallback para o fim do histórico. O cabeçalho mostra hora e “agora / há N s”.
- **Memória**: o histórico é em memória, começa quando o app inicia e não vai para o disco. Reiniciar o Snoop View zera o histórico; a tela informa isso no rodapé.
- **Armazenamento**: as séries de leitura/escrita somam os volumes monitorados; ocupação e temperatura usam o maior valor entre os discos, coerente com o alerta da Etapa 02.
- **Sem invenção**: VRAM sem sensor, ventoinha parada, perda ainda não medida e HDD sem desgaste continuam como `—`, `0` ou “medindo”, conforme o dado real.

## Etapa 04 — central do sistema

A aba Sistema deixou de ser um resumo de seis cartões e passou a ser uma central de inventário e operação somente leitura. O topo resume a estação; a coluna esquerda percorre o hardware; a direita lista os processos em tempo real.

**Topo (`.sysos`)**

- Nome da máquina, versão do Windows (com edição, release e build), arquitetura, uptime, hora do boot, versão/etapa do app, firmware (UEFI/BIOS), Secure Boot e idade da última leitura do inventário.
- O uptime é calculado a partir do boot real do Windows e avança a cada segundo; não é o tempo desde a abertura do app. O `/api/live` passou a usar `GetTickCount64`, então também não congela mais o valor no momento em que o app abriu.

**Hardware e sistema (coluna esquerda)**

| bloco | conteúdo |
|---|---|
| processador | modelo, fornecedor, socket, núcleos/threads, clock base, uso, clock e temperatura atuais, potência, máxima da sessão e caches L2/L3 |
| placa-mãe | fabricante, modelo, versão e serial |
| BIOS | fabricante, versão, data, tipo de firmware e Secure Boot |
| vídeo | GPU(s), driver, uso, temperatura, hotspot, potência, VRAM usada/total, clock de núcleo e memória nos dados ao vivo |
| memória | total, tipo, velocidade, slots ocupados, uso/livre e pentes identificados |
| armazenamento | discos físicos (modelo, capacidade, mídia/barramento, letras, saúde, temperatura, horas ligadas e desgaste quando o sensor existe) e volumes com ocupação |
| rede | interfaces, estado, link, IPv4, gateway, MAC, taxas atuais e interface ativa |
| dispositivos | dispositivos USB/PnP com fornecedor, classe e estado; total lido e quantidade exibida |
| sistema operacional | versão, build, instalação, boot, uptime, unidade do sistema, boot device, domínio, máquina e dados do app |

- O inventário vem de WMI e é carregado sob demanda; a primeira leitura fica em cache. A tela reconsulta `/api/system` a cada 20 s, e essa rota devolve valores ao vivo (GPU, discos, volumes, interfaces e rede) junto com o inventário; CPU, GPU, RAM, disco e rede do painel vêm de `/api/live`.
- O bloco de hardware rola independentemente da lista de processos, com preservação da posição ao atualizar. Campos sem sensor aparecem como `—`; não há valor inventado.

**Processos (coluna direita)**

- Tabela com **processo, PID, CPU %, memória usada, memória % e tempo de execução**. O tempo só aparece quando o Windows permite ler `StartTime`; caso contrário fica `—`.
- **Busca** por nome ou PID, **filtros** todos / usuário / serviços / ativos e **ordenação** por qualquer uma das seis colunas (clique alterna crescente/decrescente). O padrão é CPU decrescente.
- **Atualização automática a cada 2 s** enquanto a aba está aberta e a página visível; o backend enumera os processos a cada 1 s. A posição de rolagem é preservada entre atualizações.
- **Maiores consumidores**: as três maiores cargas de CPU ficam destacadas em âmbar; o resumo no topo da tabela mostra o maior consumo de CPU e de RAM. A ordenação por memória também identifica o maior consumo de RAM.
- **Somente leitura**: não existe botão, atalho ou endpoint de encerrar processo. Nenhum processo é finalizado automática ou manualmente por esta tela; o rodapé declara isso.
- A lista é completa para a leitura atual (sem limite de linhas); processos duplicados por nome representam PIDs distintos.

**Contrato e limites**

- Novas rotas: `GET /api/system` e `GET /api/processes`; ambas somente leitura e sem autenticação, como o restante do servidor local.
- `/api/processes` devolve `ts`, `total`, `readonly: true` e `items` com `pid`, `name`, `cpu`, `mem`, `memPct`, `runtime` e `session`. CPU e memória inacessíveis viram `-1`; a interface mostra `—`.
- A CPU é normalizada por núcleo lógico (soma máxima de 100 %), calculada pelo intervalo real entre amostras. O primeiro sample após abrir o app pode não ter CPU para todos os PIDs.
- Não há ação administrativa nesta etapa. Se uma ação vier a ser adicionada, ela deve exigir confirmação explícita, permissão adequada e nunca será automática.

## Compatibilidade

- Alvo real: Chrome 81 no Android 4.4.2 (SM-T211). Sem `flex gap`, `inset`, `aspect-ratio`; desfoque limitado a 6 px (mesmo custo da v1); nenhuma fonte ou imagem externa.
- Backend em .NET Framework 4.8.1; o JSON de `/api/live` só ganhou o campo aditivo `ts`, nenhum nome antigo foi removido. `/api/history` é uma rota nova, somente leitura, com séries filtradas por `series`; `/api/system` e `/api/processes` também são novas e somente leitura.
- A central técnica usa apenas CSS/JS já suportados pelo Chrome 81 (grid/flex sem `gap`, canvas 2D, `fetch`), sem biblioteca de gráficos. A aba Sistema usa o mesmo conjunto: grid sem `gap` em flex, `fetch`, `Intl.NumberFormat`, sem biblioteca ou fonte externa.
- `config.json` não é tocado: colunas, paleta, `proc` desligado e o layout largo atual continuam valendo. O painel lê `diskSel` antigo sem migração.

## Desempenho

- Captura e testes em Chrome headless (SwiftShader): 5 abas sem erros de console, sem overflow em 1024×600, 1024×505 e 1024×480; fichas e expansões testadas nas três alturas. A central técnica foi validada em 1024×600 nas seis categorias e na seleção de séries, sem erro de console; o endpoint foi testado nos cinco intervalos e o botão 24 h fica bloqueado enquanto a cobertura é insuficiente.
- A aba Sistema foi validada em 1024×600 com 220 processos: 9 blocos de hardware, tabela completa, busca, filtros, ordenação, destaque dos maiores consumidores, rolagem preservada e atualização automática, sem erro de console e sem overflow de página. O inventário também foi conferido rolando até o fim da coluna.
- `/api/history` devolve só as séries pedidas e reduz o payload (alvo de 300–1440 pontos por série). O painel continua consultando `/api/live` a cada 1 s; o histórico é atualizado a cada 5 s (10 s em 1 h, 30 s em 24 h).
- Amostra do backend estável em ~39 ms (máx. 51 ms em 10 leituras), com WMI/SMART em cache e ping em thread própria. Nesta máquina, `/api/system` respondeu em ~0,5 s na primeira leitura (WMI) e `/api/processes` devolveu ~23 KB para 220 processos. O app ficou em ~73 MB de working set e ~3,6 % de um núcleo durante 10 s de medição; a tela reconsulta `/api/system` a cada 20 s e os processos a cada 2 s, enquanto o backend amostra processos a cada 1 s.
- O desfoque é o custo dominante; por isso o raio ficou em 6 px e existe o modo leve automático. Medir no tablet após o deploy: se o modo leve entrar, o layout continua legível (sem blur).

## Rollback

```
git checkout baseline-auditoria -- SnoopView/www/index.html
```

A versão anterior também está em `Backups\SnoopView-backup-2026-12-06.zip`.

## Bandeja do Windows

O Snoop View é um app de bandeja (sem janela principal); o navegador do tablet não pode minimizar o app do PC. O botão de descanso cumpre o papel de “deixar fora do caminho” e a dica na tela lembra que o app continua na bandeja.
