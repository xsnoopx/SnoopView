# Snoop View 2.0 — Etapas 01 a 12

Redesenho completo da interface (glassmorphism premium / HUD) mantendo o contrato de dados e as seis telas originais (a Etapa 10 acrescentou a sétima tela nova, “exportar”).
A Etapa 01 foi 100% `www\index.html` (CSS + módulo `SV2`). A Etapa 02 estendeu o `App.cs` com sensores novos e ligou cada cartão a uma ficha de detalhes ao vivo. A Etapa 03 transformou a aba Detalhes em uma central técnica com histórico real, estatísticas por intervalo e seleção de séries. A Etapa 04 transformou a aba Sistema em uma central de inventário do computador e de processos, somente leitura. A Etapa 05 acrescentou uma central de alertas configurável, com limites por sensor, histerese, silenciamento e histórico local. A Etapa 06 acrescentou o histórico persistente em arquivos locais, com retenção configurável, comparação de períodos, picos, médias, temperaturas máximas e ocorrências de alertas. A Etapa 07 acrescentou a **Central de Diagnóstico**, que cruza o histórico local com a leitura atual usando regras determinísticas e permite marcar achados como analisados. A Etapa 08 transformou o **Estúdio** em um editor visual completo: dez widgets, grade configurável, encaixe, redimensionamento, temas, cores personalizadas, perfis independentes, prévia e restauração do padrão. A Etapa 09 transformou esses perfis em **perfis completos**: cada um guarda layout, widgets, sensores, tema, cores, preferências, pontos dos gráficos e intervalo de atualização, com cinco perfis prontos (Completo, Gaming, Minimalista, Monitoramento térmico e Diagnóstico) e operações de criar, renomear, duplicar, excluir, ativar, exportar e importar. A Etapa 10 acrescentou a **exportação local**: uma tela (a oitava) para salvar histórico de sensores, hardware, alertas, diagnósticos, processos e desempenho em CSV, JSON ou relatório HTML, com filtro de período e de categoria, na pasta que você escolher — sem enviar nada para a internet. A Etapa 11 unificou controles e configurações em uma tela de doze seções, aberta pela engrenagem. A Etapa 12 fechou a **arquitetura offline**: o painel não carrega nada da internet, as configurações e o histórico são gravados de forma atômica e conferidos por manifesto, e cada sensor passou a ser publicado por uma camada padronizada com estado explícito (`ok`, `estimated`, `stale`, `unavailable`, `warming`) — sem transformar sensor ausente em zero.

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

Todos vivem no `<style id="glass2">`, organizados por componente, e são usados nas seis telas.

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
| AlertIndicator | `.live` + `.abadge` | cabeçalho, contagem de alertas ativos |
| AlertCenter | `#alertCenter`, `.acbox`, `.acpane` | central modal, três abas |
| AlertActiveCard | `.acactive` | ocorrência ativa, valor, pico e silenciamento |
| AlertRuleCard | `.acrule` | limite, severidade, histerese, espera e repetição |
| AlertHistoryRow | `.achist` | registro de ocorrências resolvidas |
| LocalHistoryPanel | `#localHistory`, `.lhbox`, `.lhic` | histórico persistente, aberto pela central técnica |
| LocalSummaryCard | `.lhcard`, `.lhkv`, `.lhcmp` | médias, picos e comparação com o período anterior |
| LocalMaxTemperature | `.lhmax`, `.lhmx` | máximas de CPU, GPU, hotspot, VRAM e discos |
| LocalPeriodPicker | `#lhPeriods`, `#lhCustom`, `#lhFrom`, `#lhTo` | 24 h, 7, 30, 90 dias e intervalo personalizado |
| LocalRetentionControl | `#lhRetention`, `#lhRetCustom` | retenção de 1 a 365 dias, aplicada no servidor |
| LocalHistoryChart | `#lhChart`, `.lhstats`, `.lhtable` | série atual sólida, período anterior tracejado e picos reais na tabela |
| LocalAlertHistory | `.lhalert`, `.lhast` | ocorrências persistidas, ativas ou resolvidas |
| DiagnosticCenter | `#v6`, `.diaghero`, `.diagbar`, `.diaglist` | aba Diagnóstico (Etapa 07) |
| DiagnosticCard | `.dgcard`, `.dgsev`, `.dgmeta`, `.dgtexts` | problema, sensor, valor, condição, explicação, verificação e severidade |
| DiagnosticFilter | `.dgfilters`, `.dgperiods` | filtros por severidade/analisados e períodos de 24 h, 7 e 30 dias |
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
| StudioCanvas | `#stCanvas`, `.cblk`, `.cblk.sel` | grade 12×6 do Estúdio, com arraste, encaixe e seleção (Etapa 08) |
| ProfilePane | `#stpProfiles`, `#stProfile`, `#stImportBox` | aba Perfis do Estúdio: perfis completos, exportar e importar (Etapa 09) |
| WidgetPalette | `#stCards`, `.s8chip` | liga/desliga os dez widgets do painel |
| StudioTheme | `#stThemes`, `#stColor1`, `#stColor2`, `#stGraphColor` | seis temas e cores personalizadas |
| StudioControls | `#stGap`, `#stSnap`, `#stCols`, `#stInds` | espaçamento, encaixe, colunas e indicadores |
| LayoutProfile | `#stProfile`, `#stProfileName`, `#stProfileAdd` | perfis independentes de layout |
| StudioPreview | `#stPreview`, `#stpvBoard`, `#stpvmeta` | prévia 1024×600 sem sair do editor |

## Comportamento

- **Alertas**: a Etapa 05 substituiu os limites fixos por uma central configurável. Cada regra tem limite, severidade, histerese, espera e intervalo de repetição; o cabeçalho mostra a contagem ativa. A configuração e as 120 ocorrências recentes continuam no navegador; a Etapa 06 espelha disparos e resoluções em arquivos locais persistentes. Avisos visuais usam no máximo 2 cartões por 7 s. Nenhum alerta altera hardware.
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
- **Armazenamento**: as séries de leitura/escrita somam os volumes monitorados; ocupação e temperatura usam o maior valor entre os discos, coerente com a central de alertas da Etapa 05.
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

## Etapa 05 — central de alertas

A Etapa 05 é uma camada de interface, sem endpoint novo e sem alteração no contrato de `/api/live`. O indicador **AO VIVO** no cabeçalho virou um botão com a contagem de alertas ativos; ele abre uma central modal com três abas: **Ativos**, **Regras** e **Histórico**. As abas originais continuam iguais.

### Regras iniciais

Todas as regras nascem ligadas, com severidade **atenção**, exceto a saúde SMART, que nasce **crítico**. Os valores são pontos de partida conservadores e podem ser alterados na própria central.

| grupo | regra | padrão | histerese | espera | repetição |
|---|---|---:|---:|---:|---:|
| CPU | uso total acima do limite | 85 % | 3 p.p. | 10 s | 5 min |
| GPU | uso da GPU acima do limite | 85 % | 3 p.p. | 10 s | 5 min |
| GPU | VRAM acima do limite | 90 % | 3 p.p. | 10 s | 5 min |
| RAM | RAM usada acima do limite | 85 % | 3 p.p. | 10 s | 5 min |
| Temperatura | CPU acima do limite | 80 °C | 2 °C | 5 s | 5 min |
| Temperatura | GPU acima do limite | 78 °C | 2 °C | 5 s | 5 min |
| Temperatura | hotspot da GPU acima do limite | 92 °C | 2 °C | 5 s | 5 min |
| Temperatura | disco acima do limite | 50 °C | 2 °C | 5 s | 5 min |
| Armazenamento | volume com pouco espaço livre | 10 % | 2 p.p. | 30 s | 10 min |
| Armazenamento | saúde SMART diferente de saudável | — | — | imediata | 15 min |
| Processos | maior processo por CPU acima do limite | 60 % normalizado | 5 p.p. | 15 s | 5 min |
| Processos | maior processo por memória acima do limite | 6 GB | 512 MB | 15 s | 5 min |

- **Campos de cada regra**: nome, categoria, sensor relacionado, limite, severidade, histerese, espera, intervalo de repetição, estado ligado/desligado e silenciamento individual.
- **Limites pessoais**: os valores de temperatura são pontos de atenção definidos pelo usuário, não uma afirmação de que o hardware está em faixa perigosa. A faixa segura varia conforme o modelo da CPU, GPU ou disco; consulte a especificação do fabricante. A central escreve “acima do limite configurado”, não “temperatura perigosa”.
- **Processos**: a CPU do processo é normalizada pelo total de núcleos lógicos, como em `/api/processes`. A memória usa o maior working set da leitura atual. As regras de processo só consultam `/api/processes` enquanto pelo menos uma delas estiver ligada, mesmo com a aba Sistema fechada.
- **Somente leitura**: a central não altera clocks, tensões, potência ou ventoinhas, não encerra processos e não executa ação administrativa. Um alerta é informação e registro, não um controle.

### Como o estado é calculado

1. Cada leitura de `/api/live` atualiza as regras de CPU, GPU, RAM, temperatura e armazenamento. A leitura de `/api/system` fornece os nomes de hardware exibidos no topo da central; os valores continuam vindo das rotas ao vivo.
2. A condição precisa permanecer verdadeira por **espera** segundos antes de abrir uma ocorrência. Isso evita alertar em um pico isolado.
3. Depois de aberta, a ocorrência só fecha quando o valor volta para dentro do limite **com a margem de histerese aplicada**. A histerese evita abrir e fechar a cada amostra quando o valor oscila exatamente no limite.
4. Enquanto a ocorrência estiver ativa, o valor atual, o pico observado, a hora de início e a duração são atualizados. A repetição controla apenas um novo aviso visual; não duplica a ocorrência.
5. O histórico guarda no máximo 120 ocorrências, com nome, sensor, limite, severidade, valor detectado, detalhe (processo ou volume), início, fim, duração, estado e observação. Ocorrências ativas ao recarregar a página são encerradas como “sessão encerrada”, sem inventar um valor de normalização.
6. A severidade **crítico** usa a cor vermelha e o ponto crítico no cabeçalho; **atenção** usa âmbar. A saúde SMART é crítica por padrão, mas o texto não a trata como diagnóstico de falha.

### Notificação, silenciamento e histórico

- **Indicador**: o botão no cabeçalho mostra a contagem ativa, fica âmbar/vermelho conforme a pior severidade e lista os nomes no `title`. A contagem também aparece na aba Ativos.
- **Aviso visual**: no máximo dois cartões empilhados no canto superior direito, com valor, limite e horário; cada um sai em 7 s. Quando a central está aberta, os avisos descem para não cobrir os controles de fechar e silenciar.
- **Silenciar tudo**: desliga os avisos visuais de todas as regras; as ocorrências continuam sendo registradas e contabilizadas no cabeçalho. O botão muda para **silenciado**.
- **Silenciar regra**: desliga apenas os avisos daquela regra; a ocorrência ativa continua visível e o estado “silenciado” aparece no cartão. Reativar o som não abre uma ocorrência nova.
- **Repetição**: o aviso de uma ocorrência ativa volta a aparecer a cada intervalo configurado (30 s a 1 h), desde que não esteja silenciada. O intervalo não é um novo alerta e não altera o histórico.
- **Histórico local**: a aba Histórico mostra as ocorrências mais recentes, com data/hora, nome, valor, limite, duração, detalhe e estado. O rodapé informa que o registro é local e se as notificações estão ativas. A partir da Etapa 06, disparos e resoluções também são enviados ao backend e ficam no histórico persistente.

### Persistência e limites

- Configuração, regras ativas e as 120 ocorrências recentes ainda ficam em `localStorage`, chave `sv.alerts.v1`, por navegador/perfil. Sobrevivem a recarregar a página, mas não a limpar os dados do site, trocar de navegador ou usar outro tablet.
- A Etapa 06 acrescentou o espelho persistente: cada disparo e cada resolução é enviado por `POST /api/local/alert` e o mesmo evento é unificado pelo `id` no servidor. O painel continua precisando estar aberto para avaliar as regras; não há push, som ou serviço externo.
- `/api/live` e `/api/history` continuam com o mesmo contrato. As rotas novas são aditivas e somente leitura, exceto a gravação do próprio histórico e da retenção.
- O teste não alterou `www\config.json`; a configuração do painel e o layout continuam sob responsabilidade do Estúdio.

## Etapa 06 — histórico local persistente

A Etapa 06 separa duas coisas que antes pareciam uma só:

| camada | onde fica | duração | para que serve |
|---|---|---|---|
| central técnica | memória do app | 1 amostra/s até 24 h, zera ao fechar | sessão atual, gráficos de 1 min a 24 h |
| histórico local | arquivos em `history\` | 1 a 365 dias, conforme retenção | consultar períodos, comparar, achar picos, médias, temperaturas máximas e alertas |

O botão **histórico local** na barra da central técnica (aba Detalhes) abre o painel. O painel não substitui a central técnica; ele lê os arquivos gravados pelo backend e identifica claramente que aqueles valores são históricos, não a leitura ao vivo.

### Armazenamento

- **Amostragem**: uma linha a cada 30 s, em arquivos diários `history\YYYY-MM-DD.csv`. O caminho preferido é a pasta do executável; se ela não for gravável, o app usa `%LOCALAPPDATA%\SnoopView\history`.
- **Métricas por linha (22 colunas)**: `t,cpu,cpuClock,cpuTemp,cpuPower,gpu,gpuTemp,gpuHot,gpuMemTemp,gpuVram,ramPct,ramUsed,ramCache,ramCommit,netDown,netUp,netPing,netLoss,diskFill,diskTemp,diskRead,diskWrite`.
- **Alertas**: `history\alerts-YYYY-MM-DD.csv`, 18 colunas, com id, início, fim, atualização, regra, nome, categoria, sensor, severidade, limite, valor, pico, unidade, estado, detalhe, observação, repetição e silenciamento. Ao consultar, o backend unifica o mesmo `id` e mantém a atualização mais recente.
- **Preferências**: `history\settings.txt`, apenas `retention=N`. Nunca são gravadas dentro de `www\config.json`.
- **Retenção**: 1, 7, 30, 90 dias ou um valor personalizado de 1 a 365 dias; o padrão é 7. A limpeza remove arquivos inteiros antigos e recorta o arquivo do dia-limite pelo timestamp; ela nunca apaga `config.json`, `settings.txt`, perfis ou qualquer outro dado do app.
- **Limite de espaço**: teto de segurança de 256 MB. Se o conjunto passar disso, os arquivos de histórico mais antigos são removidos primeiro. O limite não é uma cota de instalação e não toca nas configurações.
- **Sem histórico ilimitado em RAM**: a consulta percorre os CSVs em streaming e mantém apenas os agregados de no máximo 360 intervalos por série (21 séries), não as amostras completas. A lista de alertas devolvida é limitada a 300 registros; o total é contado separadamente.

### O que o painel mostra

- **Resumo**: seis cartões — processador, placa de vídeo, memória, rede, discos e temperaturas — com média, pico, horário do pico e comparação com o período anterior equivalente. Abaixo, o bloco **temperaturas máximas** mostra CPU, GPU, hotspot, VRAM e discos, sempre como “acima do limite configurado” quando aplicável, sem afirmar que a temperatura é perigosa.
- **Séries**: categorias CPU, GPU, RAM, Rede, Discos e Temperaturas; gráfico da série atual em linha sólida e do período anterior em tracejado, com mínimo, média, máximo, pico e amostras. A tabela lista os indicadores da categoria; tocar em uma linha troca o gráfico. O gráfico usa a média de cada intervalo e a tabela preserva os picos reais.
- **Alertas**: ocorrências persistidas no período, ativas ou resolvidas, com data/hora, valor, limite, duração e detalhe. O botão **sincronizar central** reenvia as 120 ocorrências que já estavam no navegador antes da Etapa 06; o mesmo evento não é duplicado no servidor.
- **Períodos**: 24 h, 7, 30 e 90 dias, além de um intervalo personalizado por data. Botões acima da retenção ficam desabilitados. A comparação com o período anterior é limitada pela retenção: com retenção de 7 dias, uma janela de 7 dias não tem período anterior disponível; a interface mostra “sem anterior” em vez de inventar dados.
- **Retenção**: o seletor aplica no servidor e recarrega o resumo. A mudança vale para os próximos samples e para a limpeza imediata; não altera o `config.json` nem o layout.

### API aditiva

Todas as respostas usam JSON, `Cache-Control: no-store` e o mesmo servidor local já existente.

| rota | método | função |
|---|---|---|
| `/api/local/status` | GET | retenção, bytes, arquivos, amostras, alertas, primeira/última amostra |
| `/api/local/history` | GET | `days`, `from`, `to`, `compare`; devolve agregados, pontos, alertas e metadados |
| `/api/local/retention` | POST | formulário `days=1..365`; aplica e devolve o status |
| `/api/local/alert` | POST | formulário do evento de alerta; grava ou atualiza pelo id |

### Limites e transparência

- O histórico é **local ao computador**: não sobe para nuvem, não usa conta e não faz chamada externa.
- O painel precisa estar aberto para a central de alertas avaliar as regras; o histórico só pode registrar o que a página viu. Se o app ou o tablet estiverem fechados, não há evento para gravar.
- A granularidade é de 30 s; picos entre duas amostras podem não aparecer.
- A faixa segura de temperatura varia por modelo. Os limites são pontos de atenção definidos pelo usuário; a interface não declara dano, falha ou temperatura “perigosa”.
- Nenhum alerta ou histórico altera clocks, tensões, potência, ventoinhas ou processos.

## Etapa 07 — central de diagnóstico

A sexta aba, **diagnóstico**, transforma os dados já coletados em achados compreensíveis sem chamar nenhum serviço externo. Ela cruza o histórico local persistente com a leitura atual, os discos e a lista de processos. As regras são determinísticas, ficam no navegador e nunca executam reparo, limpeza, encerramento de processo, overclock ou mudança de ventoinha.

Cada cartão apresenta, na mesma ordem: **problema identificado**, **sensor ou informação relacionada**, **valor encontrado**, **condição que acionou**, **explicação possível**, **verificação sugerida** e **severidade**. O texto diferencia o que é média histórica do que é uma fotografia instantânea da leitura atual.

### Regras e limites de referência

| regra | atenção | crítico | base |
|---|---:|---:|---|
| uso sustentado de CPU | média ≥ 70 % | média ≥ 85 % | histórico |
| temperatura da CPU | máxima ≥ 80 °C | máxima ≥ 90 °C | histórico |
| uso sustentado de GPU | média ≥ 80 % | média ≥ 90 % | histórico |
| temperatura do núcleo da GPU | máxima ≥ 85 °C | máxima ≥ 95 °C | histórico |
| hotspot da GPU | máxima ≥ 100 °C | máxima ≥ 110 °C | histórico |
| temperatura da VRAM | máxima ≥ 100 °C | máxima ≥ 110 °C | histórico |
| uso de RAM | média ≥ 80 % | média ≥ 90 % | histórico |
| espaço livre em volume | ≤ 10 % | ≤ 5 % | leitura atual |
| temperatura de disco | ≥ 50 °C | ≥ 60 °C | atual ou histórico |
| processo com mais CPU | ≥ 60 % | ≥ 85 % | leitura atual |
| processo com mais RAM | ≥ 10 % da RAM | ≥ 15 % da RAM | leitura atual |
| perda de pacotes | média ≥ 5 % | média ≥ 20 % | histórico |
| oscilação de CPU | faixa ≥ 50 p.p. e 3 saltos ≥ 35 p.p. | — | intervalos do histórico |
| possível limitação de desempenho | CPU ≥ 75 % e RAM ≥ 80 % | CPU ≥ 85 % e RAM ≥ 90 % | histórico combinado |

- **Cobertura**: histórico com menos de 6 amostras ou sem série de temperatura de CPU/GPU gera um achado **informativo**, não um alerta de defeito.
- **Oscilação**: usa as médias dos intervalos devolvidos pelo histórico. A regra procura faixa ampla e saltos repetidos; não confunde um pico isolado com instabilidade do processador.
- **Processos**: a lista vem de /api/processes e é somente leitura. A porcentagem de RAM é relativa ao total instalado e a CPU é normalizada pelo backend. A regra de processo é uma fotografia, não uma média histórica.
- **Discos**: usa a leitura atual de cada volume e a temperatura por disco. Sem a leitura atual, a central pode usar a ocupação e a temperatura máximas do histórico, identificando isso no cartão.
- **Temperatura honesta**: os limites são pontos de referência locais. Os textos dizem “acima do limite de referência” e explicam que a faixa segura varia por modelo, cooler e ambiente; em nenhum lugar a tela afirma defeito físico, dano ou temperatura “perigosa”.

### Análise, filtros e estado analisado

- **Períodos**: 24 h, 7 dias e 30 dias. Botões acima da retenção configurada ficam desabilitados. O período seleciona a janela do histórico; a leitura atual e os processos continuam sendo a fotografia do momento.
- **Filtros**: todos, crítico, atenção, informativo e analisados. As contagens são recalculadas a cada análise e cada mudança de estado.
- **Marcar analisado**: cada cartão tem um botão que grava o horário e troca o texto para **reabrir**. O estado fica no localStorage, chave sv.diag.v1, com a chave composta pelo período e pelo id do achado (por exemplo, 1:cpu-temp). Assim, marcar um achado de 24 h não esconde o mesmo achado em 7 dias. Nenhum dado é enviado ao backend para essa marcação.
- **Atualização**: a central carrega ao abrir a aba e reanalisa quando o botão **analisar agora** é tocado. Ao voltar para a aba depois de dois minutos, a análise é refeita; antes disso, o resultado em memória é reaproveitado.
- **Estados vazios**: se todas as regras estiverem dentro dos limites, a tela diz que nenhuma regra ultrapassou os limites e lembra que isso não prova saúde do hardware. Se o histórico não responder, mostra erro e libera o botão para tentar de novo.

### Contrato e limites

- Nenhuma rota nova. A central usa GET /api/local/history, GET /api/local/status, GET /api/processes e GET /api/live, todos já existentes e somente leitura.
- /api/live e /api/history mantêm o mesmo contrato. A Etapa 07 é aditiva e não altera o formato de config.json, o layout do painel, o histórico técnico em memória nem a retenção.
- A análise é local e determinística. Não há IA online, conta, nuvem, telemetria ou chamada externa; o navegador não recebe nenhuma instrução para mudar o computador.
- O estado analisado é por navegador e por perfil. Limpar os dados do site, trocar de tablet ou usar outro navegador perde as marcações; o diagnóstico é recalculado a partir dos mesmos arquivos locais.
- A granularidade do histórico é de 30 s. Picos entre duas amostras podem não aparecer, e a lista de processos é uma leitura instantânea.
- O rodapé da tela declara que nenhuma otimização, reparo ou alteração é executada.

## Etapa 08 — Studio visual avançado

O Estúdio deixou de ser uma lista fixa de seis cartões e virou um **editor de layout**. A tela continua usando uma grade de **12 × 6 células**; cada widget ocupa um retângulo `[x, y, largura, altura]`. O painel publicado continua sendo a mesma página, e o botão **salvar** grava o resultado no `www\config.json` do PC.

### O que mudou

- **Dez widgets**: os seis cartões originais (processador, memória, placa de vídeo, rede, armazenamento e processos) mais **relógio, temperaturas, gráficos e alertas**. Os quatro novos começam desligados para não mexer no painel de quem já usava o app.
- **Arrastar e soltar**: segure o bloco e leve-o para outra célula. O bloco segue o encaixe escolhido (1 ou 2 células) e mostra a grade enquanto se move.
- **Redimensionar**: puxe o canto inferior direito ou use os botões **− / +** de largura e altura. O mínimo é 2 × 2; o máximo respeita as bordas da grade.
- **Colisão honesta**: ao arrastar sobre **um** bloco do mesmo tamanho, os dois trocam de lugar; se o bloco for de outro tamanho ou houver mais de um, o movimento volta e o editor avisa. Ao **ligar** um widget que não cabe, o editor procura o primeiro espaço livre; se não houver, mantém o widget desligado e explica o motivo.
- **Seleção**: o bloco selecionado ganha contorno e mostra o nome, o tamanho e as ferramentas no painel da direita. As setas do teclado movem o bloco uma célula por vez, com a mesma checagem de colisão.
- **Colunas**: os presets **3 colunas** e **2 colunas** reorganizam todos os widgets visíveis e invisíveis para o modelo correspondente. A grade interna continua 12 × 6; o preset muda o desenho, não a resolução.
- **Espaçamento**: de 0 a 16 px entre os cartões do painel, aplicado na hora.
- **Encaixe**: 1 célula (livre) ou 2 células (pares), tanto no arraste quanto no redimensionamento.
- **Grade visível**: liga/desliga apenas as linhas de referência do editor; não aparecem no painel final.
- **Auto-organizar**: **encaixar tudo** procura posições livres para todos os widgets ligados, do maior para o menor. Se algum não couber, nada é aplicado e o editor avisa.
- **Ocultar e mostrar**: o seletor de widgets funciona como indicador de presença; o botão **ocultar** remove o widget selecionado e ele pode voltar pelo mesmo seletor.
- **Indicadores por widget**: cada tipo tem sua própria lista. É possível esconder anel, núcleos, temperatura, gráfico, taxas, E/S, rodapé, segundos, data, linhas de temperatura ou lista de alertas sem trocar o tamanho do cartão.
- **Prévia**: **prévia** abre uma cópia do painel em 1024 × 600, com os gráficos redesenhados no tamanho da prévia. Ela é somente leitura e fecha por **fechar**, clique no fundo ou `Esc`.
- **Restaurar padrão**: volta ao layout de fábrica (três colunas, seis cartões originais, espaçamento 9, encaixe 1) e mantém **tema, aparência, indicadores e os demais perfis**. A ação pede confirmação e só vale depois de salvar.

### Widgets novos

| widget | conteúdo | indicadores |
|---|---|---|
| **relógio** | hora grande, segundos opcionais, data e fuso local | segundos, data |
| **temperaturas** | CPU, GPU e a maior temperatura de disco, com nota de rodapé | CPU, GPU, discos, rodapé |
| **gráficos** | três mini-gráficos de CPU, GPU e RAM com a série recente | CPU, GPU, RAM |
| **alertas** | contagem de ocorrências ativas, estado e últimas linhas; um toque abre a central de alertas | lista, rodapé |

Os widgets novos usam somente dados que o app já coleta: `/api/live`, o histórico em memória e as ocorrências locais da central de alertas. Nenhum deles liga sensor, serviço ou chamada externa.

### Temas e personalização

| tema | leitura |
|---|---|
| **Neon** | ciano, azul e verde sobre fundo escuro (padrão) |
| **Ice Blue** | azul-gelo luminoso, com versão clara legível |
| **Purple Night** | violeta e rosa sobre fundo profundo |
| **Inferno** | laranja e âmbar quentes |
| **Stealth** | verde-sálvia dessaturado, discreto |
| **Personalizado** | usa as cores primária, secundária e de gráfico escolhidas |

- **Modo**: escuro ou claro. No claro, os cartões ficam claros, os textos e números são escurecidos e os gráficos recebem um tom mais forte para continuar legíveis.
- **Cores**: primária, secundária e gráfico, com seletor de cor nativo do navegador e campo hexadecimal.
- **Acabamento**: brilho (0–100), transparência (0–85), desfoque (0–14 px) e raio dos cantos (0–26 px).
- **Papel de parede**: aurora, malha, grade ou sólido. O tema e o papel de parede são globais; não entram no perfil de layout.
- **Tema antigo**: `neon`, `fogo`, `gelo` e `roxo` continuam aceitos e são mapeados para Neon, Inferno, Ice Blue e Purple Night. Nenhum config antigo precisa ser reescrito.

### Perfis independentes

- O perfil **Padrão** existe desde o primeiro uso. É possível criar, duplicar, renomear e excluir perfis; o Padrão não pode ser excluído e o limite é de **12**.
- Cada perfil guarda **colunas, layout de todos os widgets, widgets ligados, espaçamento, encaixe e grade visível**. Aparência, tema, cores e indicadores continuam globais.
- Trocar de perfil aplica o retrato salvo imediatamente na tela; o botão **salvar** persiste o perfil ativo e todos os retratos. Criar ou duplicar não altera os outros perfis.
- O **restaurar padrão** substitui o retrato do Padrão pelos valores de fábrica e ativa esse perfil; os demais perfis continuam lá.

### Persistência e compatibilidade

- O `config.json` continua aceitando as chaves antigas `cols`, `pal`, `sparks`, `temps`, `clock`, `diskSel`, `cards` e `layout`. A Etapa 08 acrescenta, sem remover nada:

```json
{ "theme": { "name": "neon", "mode": "dark", "wallpaper": "aurora", "primary": "#22d3ee", "secondary": "#6f8cff", "graph": "#4f8bff", "glow": 100, "transparency": 18, "blur": 6, "radius": 16 },
  "grid": { "gap": 9, "snap": 1, "show": 1 },
  "ind": { "cpu": { "ring": 1, "cores": 1, "temp": 1, "detail": 1 } },
  "profiles": { "active": "Padrão", "items": { "Padrão": { "cols": 3, "layout": {}, "cards": {}, "grid": { "gap": 9, "snap": 1, "show": 1 } } } } }
```

- Um config antigo é lido com os campos novos completados em memória; nada é gravado até o usuário tocar em **salvar**. O arquivo original do app permaneceu byte a byte igual durante os testes.
- O backend continua aceitando até 64 KB no `POST /api/config`; o config da Etapa 08 é de poucos KB. Não há rota nova, migração automática nem escrita em segundo plano.
- `/api/live` e `/api/history` mantêm o mesmo contrato. A Etapa 08 é só de interface e configuração.

### Limites e transparência

- A grade é fixa em 12 × 6; o tamanho mínimo é 2 × 2. O seletor de colunas muda o modelo de distribuição, não a quantidade de células.
- Perfis guardam layout, não aparência. Para usar outra paleta, escolha o tema globalmente.
- O editor não altera hardware, não encerra processos, não instala nada e não faz chamada externa. A prévia é uma cópia local do DOM e dos canvas.
- O layout é local ao PC. O tablet só vê o resultado publicado por este app; para atualizar depois de salvar, recarregue a página no tablet.

### Verificação

- Arraste com encaixe 2 movendo o processador de `[1,1,6,3]` para `[3,1,6,3]`; os controles de tamanho reduziram a largura para 5 sem sobreposição.
- Widgets novos ligados, reposicionados, ocultados e religados; sem espaço, o relógio permaneceu desligado com aviso.
- Setas do teclado moveram o bloco selecionado e recusaram a célula ocupada; presets de 2 e 3 colunas aplicaram os modelos inclusive nos widgets ocultos.
- Seis temas e o modo claro/escuro conferidos em 1024 × 600 e 1024 × 505, sem erro de console e sem rolagem da página.
- Cores personalizadas `#ff2f9a`, `#22ffb0` e `#ffe14a` aplicadas aos acentos e ao gráfico; prévia redesenhada com as séries reais.
- Perfis independentes: Padrão em 3 colunas com armazenamento ligado; perfil de teste em 2 colunas e armazenamento desligado; voltar ao Padrão restaurou o primeiro estado.
- Salvar e recarregar preservou tema, cores, espaçamento, encaixe, indicadores e perfis. O `config.json` de teste foi restaurado depois; o arquivo real não foi alterado.

## Etapa 09 — perfis personalizados

Na Etapa 08 o perfil guardava só o layout. Agora um perfil guarda **a montagem inteira**: quais widgets estão ligados, onde cada um fica, os sensores (indicadores), o tema e as cores, as preferências visuais, os pontos dos gráficos e o intervalo de atualização. Trocar de perfil muda o painel de ponta a ponta.

### O que mudou

- **Perfis completos**: `layout`, `cards`, `grid`, `theme`, `ind`, `diskSel`, `sparks`, `temps`, `clock`, `chartLen` e `refresh` viajam juntos. O esquema é versionado (`v: 2`), então a origem do arquivo é sempre reconhecível.
- **Cinco perfis prontos** na primeira execução, ao lado do **Padrão**: **Completo** (os dez widgets, tema Neon), **Gaming** (CPU, GPU, memória e temperaturas em primeiro plano, histórico de 120 pontos, atualização de 1 s), **Minimalista** (processador, memória, rede e relógio, tema Stealth sem brilho nem desfoque, atualização de 5 s), **Monitoramento térmico** (temperaturas, gráficos e discos em tema Ice Blue) e **Diagnóstico** (processos, alertas, gráficos e rede em Purple Night).
- **Uma única semeadura**: os prontos entram apenas quando `profiles.seeded` está ausente, e o marcador é gravado no primeiro **salvar**. Um perfil pronto apagado **não volta** a aparecer.
- **Operações**: criar (até 12 perfis), renomear, duplicar (nome automático `X 2`, `X 3`…), excluir, ativar, **exportar atual**, **exportar todos** e **importar**. O **Padrão** é protegido: não pode ser renomeado nem excluído, e é para ele que a tela volta quando o perfil ativo desaparece.
- **Troca imediata**: o seletor aplica o perfil na hora, chamando antes o mesmo retrato usado ao salvar, para não perder ajuste feito à mão. Nada é gravado antes de tocar em **salvar no PC**.
- **Ativação explícita**: um perfil importado **não** se torna ativo; ele entra na lista para você escolher.
- **Novas chaves ajustáveis por perfil**: **pontos dos gráficos** (30, 60, 90, 120 ou 180 pontos) e **atualização do painel** (1, 2, 5 ou 10 s). As duas opções também valem para a central técnica e o histórico, então a atualização lenta reduz o tráfego do tablet na mesma medida.

| Perfil | widgets | tema | histórico | atualização |
|---|---|---|---|---|
| Padrão | os que já estavam na tela | o que já estava | 90 | 1 s |
| Completo | todos os dez | Neon | 90 | 1 s |
| Gaming | processador, GPU, memória, temperaturas, gráficos, rede | Inferno | 120 | 1 s |
| Minimalista | processador, memória, rede, relógio | Stealth | 60 | 5 s |
| Monitoramento térmico | temperaturas, gráficos, processador, GPU, armazenamento | Ice Blue | 180 | 2 s |
| Diagnóstico | processos, alertas, gráficos, rede, processador, memória | Purple Night | 90 | 2 s |

### Exportar e importar

| Passo | O que acontece |
|---|---|
| **exportar atual** / **exportar todos** | a tela monta o pacote e baixa um único arquivo `.json` pelo Chrome. Nada é enviado para fora do PC. |
| **importar** | abre o seletor de arquivos do próprio Chrome (limite de **256 KB**). |
| leitura | o JSON é lido como texto, o BOM é ignorado e o `JSON.parse` acontece dentro de `try`. |
| validação | formato e versão do pacote, quantidade de perfis, nome, layout, colisão de widgets, tema, cores, preferências, pontos dos gráficos e atualização. Cada erro aparece escrito na tela, com o nome do perfil. |
| prévia | a caixa mostra quantos perfis passaram na validação e quais nomes serão usados. Só então o botão **importar** é habilitado. |
| aplicação | o perfil é **remontado campo por campo** em um objeto novo. Nada do arquivo é reaproveitado por referência. |

O caminho de importação **não executa código**: não há `eval`, `new Function`, `innerHTML` com dado importado nem chamada de rede. Nomes com `__proto__`, `constructor` ou qualquer campo de `Object.prototype` são recusados, os textos entram por `textContent`, e o total de perfis depois da importação não passa de 12. Perfis do formato antigo (Etapa 08) são aceitos e recebem o tema e os indicadores atuais; o arquivo exportado da Etapa 08 também continua importável.

```json
{ "format": "snoopview-profiles", "version": 1, "app": "Snoop View", "exportedAt": "2026-12-06T16:10:00.000Z", "active": "Padrão",
  "profiles": [ { "name": "Gaming", "data": { "v": 2, "cols": 3, "layout": {}, "cards": {}, "grid": {}, "theme": {}, "ind": {}, "diskSel": "*", "sparks": 1, "temps": 1, "clock": 1, "chartLen": 120, "refresh": 1000 } } ] }
```

### Persistência e compatibilidade

- O `config.json` continua aditivo. A Etapa 09 acrescenta `chartLen`, `refresh` e `profiles = { active, seeded, items }`, com os itens no formato novo. Nenhuma chave antiga foi removida.
- Um `config.json` da Etapa 08 (perfis só de layout) é lido sem migração: cada retrato antigo é completado com o tema, os indicadores e os discos atuais. O arquivo original permaneceu **byte a byte igual** (240 bytes, SHA-256 `8CF2747F…F91D247`) durante toda a implementação.
- Perfis são atualizados ao salvar; trocar de perfil não grava nada. O backend segue com o limite de 64 KB no `POST /api/config`; mesmo com 12 perfis completos o corpo fica bem abaixo disso.
- `/api/live`, `/api/history`, `/api/system`, `/api/processes` e as rotas locais mantêm o mesmo contrato. **Nenhuma rota nova.**
- O tema e os indicadores continuam existindo no topo do config para compatibilidade; a fonte da verdade passou a ser o perfil ativo.

### Limites e transparência

- O app não instala nada, não baixa nada e não executa comandos vindos de arquivo. Importar só muda a montagem da tela.
- Nenhuma configuração de hardware é alterada; a central de diagnóstico continua apenas informativa.
- Um perfil importado não substitui outro: nomes repetidos ganham ` (2)`, ` (3)` e assim por diante.
- O tablet precisa recarregar a página depois de salvar; o app em si não precisa ser reiniciado.

### Verificação

- Config antigo da Etapa 08: carregou com seis perfis (Padrão + os cinco prontos), Padrão mantendo o recorte e o tema atuais; perfis com só layout foram completados com tema e indicadores.
- Os cinco prontos foram ativados e fotografados em 1024 × 600: cada um liga os widgets certos, com o tema, os gráficos e a atualização prometidos.
- Criar, renomear, duplicar e excluir conferidos; **Padrão** com os botões desligados; excluir o perfil ativo voltou para o Padrão.
- Exportar atual (1 perfil, 3 KB) e exportar todos (6 perfis, 17 KB) com os dados completos.
- Importar: arquivo válido mostrou **1 perfil validado** e aplicou como `Importado 09` sem roubar o perfil ativo; arquivo malicioso, nome gigante e widgets sobrepostos foram recusados com mensagem clara; nenhum script executado.
- Salvar e recarregar preservou perfil ativo, widgets, tema, pontos dos gráficos e atualização; um perfil pronto apagado não voltou e um perfil importado continuou lá.
- Prévia, modo claro e a caixa de importação conferidos em 1024 × 600 sem erro de console e sem rolagem da página; o arquivo real do app não foi alterado.

## Etapa 10 — exportação de dados

A oitava tela (**exportar**) leva para fora do painel o que o Snoop View já mostra: histórico de sensores, hardware, alertas, diagnósticos, processos e desempenho. Três formatos, filtro de período e de categoria, e o arquivo gravado na pasta que você escolheu — dentro do PC.

### O que mudou

- **Nova tela `exportar`** (sétima pílula do topo, ícone de download, hash `#exportar`). Painel esquerdo com formato, período e categorias; painel direito com o que vai no arquivo e o botão **gerar arquivo**; o resultado (lista de arquivos gravados, com tamanho e botão **abrir**) aparece abaixo do botão.
- **Três formatos**: **CSV** (um arquivo por categoria), **JSON** (um único arquivo com tudo o que foi marcado) e **HTML** (relatório pronto para abrir no navegador, com cartões de resumo, tabela de sensores, hardware, alertas, diagnósticos e processos).
- **Período**: 24 h, 7 dias, 30 dias, tudo ou **período** (data de início e de fim, digitadas no tablet). Os atalhos que pedem mais tempo do que o histórico guardado ficam desligados, com o motivo no `title`.
- **Categorias**: sensores, hardware, alertas, diagnósticos, processos e desempenho; cada chip liga/desliga e o contador mostra quantas estão marcadas.
- **Pasta de destino**: mostrada no topo. **escolher pasta** abre a janela nativa do Windows (no PC ou a partir do toque no tablet), **abrir pasta** mostra no Explorador onde os arquivos foram parar. O padrão é `Documentos\SnoopView\Exportações`; a escolha fica em `history\export.txt`.
- **Nada é sobrescrito**: um nome já existente recebe `-2`, `-3`… (`snoopview-20261206-2324-relatorio-2.html`).
- **Tema claro** também coberto, como nas outras telas novas.

### O que vai em cada arquivo

| Categoria | Arquivo CSV | Conteúdo |
|---|---|---|
| sensores | `…-sensores.csv` | `timestamp_ms,data_hora_local` e as 21 séries do histórico local (CPU, memória, GPU, rede, discos, temperaturas). Sensor indisponível fica em branco. |
| hardware | `…-hardware.csv` | `secao,item,valor,unidade`: CPU, placas de memória (pente a pente), GPU com VRAM, discos e rede. |
| alertas | `…-alertas.csv` | as 18 colunas do histórico local: regra, nome, categoria, sensor, severidade, limite, valor, pico, estado, observação. |
| diagnósticos | `…-diagnosticos.csv` | `severidade,titulo,sensor,valor,condicao,explicacao,como_verificar`. |
| processos | `…-processos.csv` | `posicao,processo,pid,cpu_percentual,memoria_mb,memoria_percentual,sessao,tempo_de_vida_s`. |
| desempenho | `…-desempenho.csv` | `serie,nome,grupo,unidade,amostras,minimo,minimo_em,media,maximo,maximo_em,ultimo`. |

O JSON tem `aplicativo`, `versao`, `etapa`, `gerado_em`, `maquina`, `origem`, `enviado_para_internet` (sempre `false`), `aviso`, `periodo`, `retencao_dias`, `categorias` e um bloco por categoria. O HTML leva o mesmo conteúdo em forma de relatório, sem scripts, sem CSS externo e com o aviso de que os números são leitura local.

### Como o arquivo é gravado

| Passo | O que acontece |
|---|---|
| montagem | o navegador monta o texto. Sensores e alertas vêm de `POST /api/export/raw?what=sensores|alertas`, que gera o CSV grande pelo próprio histórico — o tablet não precisa baixar amostra por amostra. |
| envio | `POST /api/export/save?name=…&ext=…` com o texto puro no corpo (limite de 32 MB por arquivo; o navegador avisa antes de mandar). |
| gravação | o app limpa o nome (só letras, números, espaço, `-` e `_`, até 90 caracteres), garante a extensão (`csv`, `json`, `html`) e grava com UTF-8 na pasta escolhida. |
| resposta | `{ok, file, path, folder, bytes, format}`; a tela mostra o nome, o tamanho e o botão **abrir**. |
| abrir | `POST /api/export/open?what=file&name=…` só abre arquivo que esteja **dentro** da pasta de exportação (`File.Exists` + pasta-pai igual à raiz); qualquer outro caminho cai para “abrir a pasta”. |

### Rotas

| Rota | Método | O que faz |
|---|---|---|
| `/api/export/status` | GET | pasta atual, pasta padrão, se é gravável, formatos e `local: true` |
| `/api/export/folder` | GET / POST | lê a pasta; com `path=…` valida (absoluto, existe, gravável) e grava a escolha; sem `path` abre a janela do Windows |
| `/api/export/raw` | POST | CSV gerado no servidor (`what=sensores` ou `what=alertas`), com `from`/`to` em milissegundos |
| `/api/export/save` | POST | grava o corpo em `name`.`ext` na pasta de exportação |
| `/api/export/open` | POST | abre a pasta ou um arquivo dela no programa padrão |

Todas passam por `LocalOnly`: pedido vindo de endereço que não é da rede local recebe **403** e nada é gravado. As quatro rotas de escrita recusam GET com **405**.

### Nada sai para a internet

- Quem monta e grava o arquivo é o próprio app, no PC; nenhuma chamada de rede é feita pelo processo de exportação.
- O `www\index.html` continua sem script, fonte, imagem ou CSS de fora; durante os testes a página não fez nenhuma requisição para fora de `127.0.0.1:8090` / `192.168.1.240:8090` (0 de 19 requisições externas).
- O JSON e o HTML declaram `enviado_para_internet: false` e mostram na tela: “local, nada vai para a internet”.
- Mandar o arquivo para alguém é uma ação sua, fora do app.

### Privacidade do que sai

- O CSV de processos e o JSON listam o nome dos programas abertos; o JSON e o HTML levam o nome da máquina e o modelo do processador.
- A tela avisa antes de gerar: para um relatório mais curto, desligue **processos**.
- A pasta escolhida pode ser em qualquer lugar do PC — inclusive um pendrive —, então quem decide para onde o arquivo vai é você.

### Etapa 11 — controles e configurações

Uma tela a mais, fora das sete pílulas: a **engrenagem** no canto direito do topo (ou `#ajustes`, ou `?abrir=config`) abre os ajustes do app em uma única página, com doze seções na coluna da esquerda — na ordem em que o pedido foi escrito. Cada controle vale na hora e é gravado sozinho; não existe botão “salvar”.

### As doze seções

| Seção | O que ajusta | Onde fica |
|---|---|---|
| **frequência** | leitura dos sensores (1, 2, 3, 5 ou 10 s) e ritmo de redesenho da tela | `history\settings.txt` (`collect=`) e `www\config.json` (`refresh`) |
| **temperatura** | °C ou °F em cartões, gráficos, abas e limites das regras | `config.json` (`units.temp`) |
| **velocidade** | automático (B/s, KB/s, MB/s), MB/s fixo ou Mbps | `config.json` (`units.speed`) |
| **temas** | os seis temas, modo escuro/claro e papel de parede, com atalho para o editor | `config.json` (`theme`, `pal`) |
| **alertas** | resumo das regras ativas, avisos, alertas guardados, leitura de processos e atalho para a central | `config.json` (`rules`, `procs`) |
| **histórico** | gravar a cada 10…300 s, guardar de 1 a 365 dias, tamanho e arquivos em uso | `history\settings.txt` (`amostra=`, `retencao=`) |
| **inicialização** | iniciar com o Windows (liga/desliga a chave de registro) | `HKCU\…\Run\SnoopView` |
| **bandeja** | balão ao abrir e botão que abre o painel no navegador do PC | `history\settings.txt` (`balao=`) |
| **notificações** | avisos ligados/desligados, prioridade mínima e espera para repetir, com aviso de teste | `config.json` (`notif`) |
| **perfis** | ativar, criar, duplicar, renomear e excluir perfis completos | `config.json` (`profiles`) |
| **exportação** | formato padrão (CSV, JSON ou HTML), pasta de destino e atalho para a tela exportar | `history\settings.txt` (`formato=`) e `history\export.txt` |
| **restaurar** | layout, tema e preferências do painel; coleta+formato; bandeja; histórico | cada um na sua área |

### Duas frequências, de propósito

O pedido avisa para não ler demais a máquina. A tela separa **coleta** (quanto tempo o app espera para ler CPU, memória, discos e rede de novo) de **redesenho** (quantas vezes a página se repinta com o que já tem). A coleta é a que custa caro: no PC de teste, com a mesma tela aberta no Chrome, o processo ficou em **2,42 % de um núcleo coletando de 1 em 1 s** e **0,31 % coletando de 10 em 10 s** — oito vezes menos. O padrão continua 1 s; quem só quer olhar o painel de vez em quando pode ir para 5 ou 10 s sem perder nenhum alerta, porque a central de alertas usa a mesma amostra.

O texto embaixo do título mostra as duas frequências em uso (“coleta 1 s · tela 1 s”), para não confundir uma com a outra.

### Unidades sem migrar dados

Trocar a temperatura para Fahrenheit não reescreve histórico, exportação nem `config.json`: a leitura continua em °C e a conversão acontece na hora de mostrar — inclusive nos limites das regras de alerta, que aparecem em °F quando a unidade é °F. O mesmo vale para a velocidade: bytes por segundo continuam sendo o dado guardado; a tela escolhe entre automático, MB/s e Mbps.

### Como cada ajuste é aplicado

| Ajuste | Caminho | Confirmação |
|---|---|---|
| coleta, balão, formato | `POST /api/app/settings` | `{"ok":true,…}` e linha em `history\eventos.log` |
| amostra e retenção | `POST /api/local/status?sample=` / `?retention=` | o status volta com o valor novo |
| unidades, temas, avisos, perfis | `POST /api/config` (o mesmo do studio) | `config.json` regravado |
| iniciar com o Windows | `POST /api/app/settings` com `autostart=1/0` | a chave de registro aparece/some |
| restaurar | os três do studio + três botões próprios | o rodapé diz o que voltou ao padrão |

### Nada de tela sem resposta

Enquanto as preferências do servidor não chegam, as seções que dependem delas mostram “lendo as preferências…” em vez de um interruptor que não faz nada. O rodapé repete a última ação (“preferência aplicada”, “aviso de teste enviado”, “perfil Padrão não pode ser excluído”) e o **eventos.log** guarda as 60 últimas linhas para conferir depois.

### Compatibilidade

- `/api/live`, `/api/history`, `/api/system`, `/api/processes`, `/api/config` e as rotas locais e de exportação mantêm o contrato. `/api/app/settings` e `/api/app/log` são novas e só leem/gravam preferências próprias.
- `www\config.json` continua aditivo: `units`, `notif` e as chaves antigas convivem; abrir o app com o arquivo de antes não muda nada até você tocar em um controle.
- O histórico continua em °C e em bytes/s; a unidade é só de exibição, então nenhum arquivo antigo fica inconsistente.
- Nada de reparo, limpeza, otimização ou encerramento: iniciar com o Windows é a única escrita fora das pastas do app (chave de registro do usuário) e é desfeita pelo mesmo interruptor.
- CSS/JS de sempre (Chrome 81): sem `gap` em flex, sem `inset`, sem `aspect-ratio`; a tela de ajustes não carrega nada de fora.

### Verificação

- As doze seções cabem em 1024×600: coluna de 148 px com as doze abas em 413 px de altura e cada painel também em 413 px, sem rolagem e sem cortar o rodapé; nenhum erro de console em nenhuma das doze.
- Frequência: 1 s → 5 s → **restaurar coleta e formato** voltou a 1 s e CSV (`collectMs` e `exportFormat` conferidos no `/api/app/settings`); a linha “preferencia aplicada: collectMs” aparece no `/api/app/log`.
- Unidades: °C ↔ °F converteu os mesmos sensores na hora (48,4 °C / 49,8 °C viraram 119,1 °F / 121,6 °F) e os limites das regras acompanharam; velocidade em automático, MB/s e Mbps.
- Temas: trocar de tema no seletor aplica na hora e mantém o perfil ativo; o tema escolhido sobrevive ao recarregar a página.
- Alertas: o resumo mostra as regras ligadas e quantos alertas existem no histórico local; desligar a leitura de processos não afeta o resto do painel.
- Histórico: amostra 30 s → 120 s → **restaurar histórico** voltou a 30 s e 7 dias (`/api/local/status`).
- Inicialização: ligar criou `HKCU\…\Run\SnoopView`; desligar removeu a chave e o interruptor voltou sozinho ao estado real.
- Bandeja: o balão ao abrir ligou/desligou pelo interruptor e o botão “abrir o painel no navegador” respondeu `{"ok":true}`.
- Notificações: prioridade mínima e espera foram gravadas (`notif:{"on":1,"min":"crit","dedupe":300}`) e voltaram para atenção/1 min; o botão de teste mostrou o quadro “Aviso de teste” na hora.
- Perfis: ativar **Completo** aplicou o tema neon; voltar para **Gaming** devolveu o tema ice. Excluir o perfil **Padrão** foi recusado com a mensagem certa e os seis perfis continuaram intactos.
- Restaurar: com coleta em 5 s, **restaurar coleta e formato** voltou para 1 s; com amostra em 120 s, **restaurar histórico** voltou para 30 s.
- Endereços diretos: `?abrir=config` e `#ajustes` abrem a tela já no primeiro painel; a engrenagem fica acesa enquanto os ajustes estão abertos e apaga ao voltar para o painel.
- Header: sobram 10 px entre a última pílula e o “AO VIVO”; a engrenagem termina em 936 px de 996 px.

## Etapa 12 — arquitetura offline e integridade dos dados

O painel inteiro é local. `www\index.html` não contém nenhuma referência `http(s)://`; o app
serve HTML, CSS, JavaScript, imagens e fontes do próprio disco. Não há login, conta, CDN,
telemetria, fonte remota nem biblioteca carregada pela internet. O tablet só se comunica com
o endereço do PC na rede local.

### Camada de sensores

`Sensors.cs` concentra a leitura em `SensorReading` + `SensorHub`, entre a coleta e a interface:

```
Sampler.Sample() ──► SensorHub.Publish(métricas, ts, collectMs, primeiroCiclo)
                         ├── /api/live        (resumo aditivo em "sensor")
                         ├── /api/sensors     (lista completa, somente leitura)
                         └── tela Offline     (contagens e problemas atuais)
```

Cada leitura publica `id`, `category`, `name`, `value`, `unit`, `source`, `device`, `ts`,
`age`, `state`, `est` e `ttl`; `value` é `null` quando não existe leitura — nunca `0` por
ausência. Os estados são:

| estado | quando | na tela |
|---|---|---|
| `ok` | leitura real dentro do TTL | valor normal |
| `estimated` | valor calculado (clock pela média dos núcleos) | prefixo `≈` |
| `stale` | já foi lido, mas o ciclo atual não trouxe o sensor | último valor + `há N s` |
| `unavailable` | hardware não oferece ou não respondeu | vazio/`—`, nunca zero |
| `warming` | primeiro ciclo, sem leitura ainda | `aguardando` |

`End()` marca como `stale` tudo que não foi tocado no ciclo; `Fail()` faz o mesmo quando a
coleta inteira falha, sem apagar valores nem derrubar a tela. O TTL padrão é
`max(2500 ms, 3 × intervalo de coleta)`; armazenamento (discos/histórico) usa 45 s e ping 15 s.

`/api/live` e `/api/history` mantêm o contrato anterior. O primeiro ganhou `cpu.mhzEst` e o
objeto aditivo `sensor` (`counts`, `states`, `age`, `est`, `off`, `failures`), consumido pelos
selos do cartão de temperaturas e pelo resumo do cabeçalho. A interface não importa nenhuma
biblioteca de hardware: só lê JSON.

### Gravação e recuperação

- `www\config.json`, `history\settings.txt`, `history\app.txt` e `history\export.txt` são
  gravados em arquivo temporário e trocados com `File.Replace` (com fallback de cópia), então
  uma queda no meio da escrita não deixa arquivo truncado.
- `POST /api/config` valida que o corpo é um objeto JSON balanceado antes de gravar; corpo
  inválido responde **400** e o arquivo anterior fica intacto.
- Na inicialização, `Integrity.Init` compara SHA-256 e tamanho de cada arquivo com o manifesto
  `history\integridade.txt` e registra em `history\eventos.log` o que mudou fora do app.
- `config.json` inválido é copiado para `history\recuperados\config-<data>.json` e substituído
  pelo último backup válido (`config-ultimo.json`); sem backup, o app grava `{}` e continua.
- `GET /api/integrity` devolve `files` (nome, papel, tamanho, SHA-256, estado), `history`
  (arquivos, linhas conferidas, malformadas, carimbos inválidos), `offline` (links externos,
  CSP, tamanho do HTML) e `checks` (`json`, `manifest`, `history`, `offline`, `writable`).
- Todas as respostas HTML e JSON levam `Content-Security-Policy` restritiva (`default-src
  'self'`, sem iframe/object), `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`
  e `Permissions-Policy` sem câmera, microfone ou geolocalização.

### Verificação medida

- **Rede:** captura CDP de 7 s no painel: 24 requisições, 11 URLs únicas, **um único host**
  (`127.0.0.1:8090`) e **0 requisições externas**; nenhuma exceção de JavaScript.
- **Sensores:** 35 leituras publicadas, **34 `ok`** e 1 `unavailable` (temperatura de VRAM que
  o adaptador não informa). Sem a DLL do LibreHardwareMonitor: 24 `ok`, 11 `unavailable`, app
  abriu e o restante continuou atualizando; CPU/GPU seguiram via Afterburner quando disponível.
- **Zero × ausente:** `Put(0, ok)` devolveu `state:"ok", value:0`; leitura sem sensor devolveu
  `value:null` e `unavailable`; após 500 ms acima do TTL, `value:7.25` virou `stale` (valor
  preservado, sem virar zero). `Fail()` marcou tudo como `stale` e manteve o último valor.
- **Config:** corpo inválido → **400**, SHA-256 do arquivo igual antes e depois, sem `.tmp`.
  `config.json` corrompido e app reiniciado → `recoveries:1`, cópia de 16 B em `recuperados`,
  backup válido restaurado (6.989 B) e `checks.json:true`; o JSON restaurado ficou semanticamente
  idêntico ao original.
- **Histórico:** 776 linhas conferidas, **0 malformadas**, **0 carimbos inválidos**; o arquivo
  continua crescendo entre reinícios e a retenção não toca no `config.json`.
- **Interface:** 13 seções cabem na barra de 415 px sem rolagem; os selos de temperatura mostram
  `sem sensor`/`há N s` e o cartão mostra `sensores 33/35 · 2 sem sensor` (ou a contagem do
  momento), sem overflow em 1024×600.

### Limitações conhecidas

- O contrato de sensores é tão bom quanto o que o hardware expõe: VRAM, ventoinha, tensão ou
  SMART podem não existir; nesse caso o estado é `unavailable`, não um valor inventado.
- A idade de `stale` é exibida em segundos e cresce com o tempo; o app não “rejuvenesce” uma
  leitura antiga.
- A recuperação automática cobre o `config.json`. Arquivos CSV do histórico são somente
  verificados (linhas e carimbos); não são reescritos nem reparados.
## Etapa 13 — desempenho e estabilidade

### Coleta fora da interface

- A leitura dos sensores saiu do timer da interface: existe uma thread própria
  (`snoop-sample`, prioridade abaixo do normal) que acorda por evento, faz a amostra e dorme
  pelo intervalo escolhido. A tela só lê o último quadro pronto, sob um `lock` curto.
- Nenhuma rota espera a leitura terminar para responder. Trocar a frequência na tela de
  configurações vale na hora (a thread é acordada) e sair do app não espera o fim do ciclo.
- `/api/live`, `/api/history`, `/api/system` e `/api/processes` reaproveitam a mesma amostra:
  cada leitura de sensor acontece uma vez por ciclo, não uma vez por requisição.

### Falhas isoladas por área

- Cada área tem o próprio `try/catch` — `cpu`, `memoria`, `rede`, `temperaturas`, `discos`,
  `gpu`, `processos`, `sensores`, `historico` e `historico-local`. Uma exceção em WMI, PDH, ping,
  SMART ou GPU vira uma linha em `/api/perf` (`stageErrors`) e as outras áreas continuam.
- Se uma área falhar, o quadro anterior daquela área é mantido; o restante da tela segue
  atualizando. Nada derruba o monitoramento inteiro.

### Memória sob controle

- O histórico em memória é um buffer circular de **86 400 pontos** (24 h a 1 s). Os pontos
  vencidos são descartados em bloco a cada 2 048, e a leitura copia só os pontos vivos.
- Medição de 84 s: working set **77,4 → 77,5 MB** (+0,1 MB), memória privada **53,7 MB** estável,
  handles 665 → 664 e 693 amostras com **0 falhas**.
- No navegador (90 s, aba visível): heap entre **1,63 e 2,06 MB**, DOM **1 122 nós** do começo ao
  fim (nem um nó a mais), **90 requisições** de `/api/live`, **0 gradiente** criado e atraso de
  temporizador **médio 0 ms / máximo 2,5 ms**.

### Tela que não redesenha à toa

- Um único temporizador encadeado (`setTimeout`), uma requisição por vez: se a anterior não
  terminou, o ciclo é pulado; pedido travado é abortado em 4 s. Aba escondida cai para 5 s.
- A cada troca de tela só o que está visível é pintado (cartões ou detalhes) e o último quadro
  é reaproveitado. Nenhum canvas escondido é redesenhado.
- Gradientes de canvas ficam em cache por canvas/tamanho/cor. Textos, medidores, barras,
  barras por núcleo, mini blocos e listas só são reescritos quando o valor muda.
- A medição de FPS roda só nos primeiros 25 s de arranque; depois nada fica a 60 Hz para sempre.
  O ajuste de escala perdeu o `setInterval` de 800 ms (fica só no `resize`/fullscreen).
- A bandeja bate um vigia a cada 2 s e registra o atraso em `/api/perf` (`ui.lagMs`),
  mostrando na prática que a interface não é bloqueada pela coleta.

### Rota aditiva

- `GET /api/perf` (somente leitura): `worker`, `intervalMs`, `samples`, `lastMs`, `ageMs`,
  `failures`, `history{points,capacity}`, `ui{lagMs,maxMs}`, `gc`, `workingSet`,
  `privateBytes`, `threads`, `handles`, `lastError` e `stageErrors`. `/api/live` e
  `/api/history` não mudaram.

### Verificação medida

- `/api/perf` depois de 8 amostras: `worker:true`, `intervalMs:1000`, `failures:0`,
  `history:{points:8,capacity:86400}`, `ui:{lagMs:0,maxMs:0}`, `lastMs:24`, 25 threads.
- `lastMs` (40–50 ms de coleta) não aparece em atraso de interface: a coleta é
  assíncrona e a resposta de `/api/live` continua em dezenas de milissegundos.
- 7 telas em 1024×600 sem rolagem (`scrollWidth` 1024, `scrollHeight` 600), **0 erros de
  console**, 13 seções de configuração na barra de 415 px, selo `sensores 34/35`.

## Compatibilidade

- `/api/live`, `/api/history`, `/api/system`, `/api/processes`, `/api/config` e as rotas locais mantêm o mesmo contrato. As rotas de exportação são novas e só leem.
- Exportar não altera `www\config.json`, o histórico local nem as configurações de refino/retenção. A única escrita fora da pasta de exportação é `history\export.txt` (a pasta escolhida).
- Nada de reparo, limpeza, otimização ou encerramento de processo: a tela só lê o que já existe.
- CSS/JS de sempre (Chrome 81): grid sem `gap` em flex, `Blob`, `fetch`, `<input type="date">`; nenhuma biblioteca externa.

### Verificação

- CSV completo em 251 ms: 6 arquivos (`-sensores.csv` 77,3 KB com 458 amostras, `-alertas.csv` 901 B, `-hardware.csv` 2,0 KB, `-processos.csv` 7,9 KB com 202 linhas, `-desempenho.csv` 2,0 KB com 21 séries, `-diagnosticos.csv` 70 B só com o cabeçalho por não haver achado).
- JSON em 80,9 KB, com todas as chaves esperadas, `enviado_para_internet: false`, 20 séries, **55 itens de hardware**, 4 alertas, 216 processos e 20 séries de desempenho; HTML de 19,4 KB aberto em `file://` com 5 tabelas, incluindo as **55 linhas do inventário de hardware** (sistema, processador, pentes de memória, GPU, discos e rede) e nenhum script ou link externo.
- Segundo arquivo no mesmo minuto recebeu `-relatorio-2.html`; nenhum arquivo existente foi sobrescrito.
- Filtros: **24 h** + só hardware e processos gerou exatamente 2 arquivos; **período** 05/12 → 06/12 mostrou o intervalo escolhido (`05/12 00:00 → 06/12 23:59`); desmarcar categorias atualiza a contagem (`6 de 6` → `5 de 6`) e a lista de arquivos antes de gerar; ao ligar o período personalizado as datas já vêm preenchidas (de `29/11` até hoje), sem “período inválido”; **30 dias** ficou desligado porque a retenção é de 7 dias.
- Unidades conferidas: memória e discos em GB (não mais bytes), temperatura indisponível como célula vazia em vez de `-1`.
- Janela de pasta: abrir e fechar deixa a pasta intacta e responde `{"ok":false,"canceled":true}`.
- Segurança: `name=..%2F..%2Fevil.txt` foi bloqueado e reaproveitou a abertura da pasta; uma extensão diferente de csv/json/html responde `{"ok":false,"error":"formato não permitido"}`; nada foi criado fora da pasta escolhida.
- Rotas de escrita (`save`, `raw`, `open`, `folder`) recusam GET com **405**.
- Header do painel: os sete botões de tela cabem agora em 1024 px sem estourar a largura (o `scrollWidth` era 1029 px e voltou a 1024 px).
- Depois dos ajustes finais a verificação foi refeita: as sete telas abrem em 1024×600 sem rolagem, sem erro de console e com o painel ao vivo funcionando (relógio e CPU atualizando).
- Tema claro e escuro conferidos em 1024×600 sem erro de console e sem rolagem de página.
## Compatibilidade

- Alvo real: Chrome 81 no Android 4.4.2 (SM-T211). Sem `flex gap`, `inset`, `aspect-ratio`; desfoque limitado a 6 px (mesmo custo da v1); nenhuma fonte ou imagem externa.
- Backend em .NET Framework 4.8.1; o JSON de `/api/live` só ganhou o campo aditivo `ts`, nenhum nome antigo foi removido. `/api/history` é uma rota nova, somente leitura, com séries filtradas por `series`; `/api/system` e `/api/processes` também são novas e somente leitura. A Etapa 06 acrescenta `/api/local/status`, `/api/local/history`, `/api/local/retention` e `/api/local/alert`, todas locais e aditivas.
- A Etapa 07 não acrescenta rota: usa `/api/local/history`, `/api/local/status`, `/api/processes` e `/api/live`. A central técnica usa apenas CSS/JS já suportados pelo Chrome 81 (grid/flex sem `gap`, canvas 2D, `fetch`), sem biblioteca de gráficos. A aba Sistema usa o mesmo conjunto: grid sem `gap` em flex, `fetch`, `Intl.NumberFormat`, sem biblioteca ou fonte externa. O histórico local usa o mesmo CSS/JS, XHR/fetch e canvas 2D; não adiciona dependência, fonte ou chamada externa. A Etapa 08 também não acrescenta rota: o Estúdio usa CSS grid, eventos de ponteiro, canvas 2D e `confirm` nativo; a prévia clona o DOM e redesenha os canvas. O layout novo não depende de `gap` em contêiner flex, `aspect-ratio`, `inset` nem de biblioteca externa.
- A Etapa 10 acrescenta cinco rotas locais — `/api/export/status`, `/api/export/folder`, `/api/export/raw`, `/api/export/save` e `/api/export/open` —, todas somente para gravar e abrir arquivos na pasta escolhida e todas bloqueadas (`LocalOnly`) para endereços fora da rede local. O restante continua igual.
- A Etapa 09 também não acrescenta rota: exportar usa `Blob` + `URL.createObjectURL` e importar usa `FileReader` (ou `File.text`) do próprio navegador, com validação em JavaScript puro. Continua sem `eval`, sem biblioteca, sem chamada externa.
- `config.json` não é tocado: colunas, paleta, `proc` desligado e o layout largo atual continuam valendo. O painel lê `diskSel` antigo sem migração. A retenção fica em `history\settings.txt`, não no `config.json`.

## Desempenho

- Captura e testes em Chrome headless (SwiftShader): painel e seis abas sem erros de console, sem overflow em 1024×600, 1024×505 e 1024×480; fichas e expansões testadas nas três alturas. A central técnica foi validada em 1024×600 nas seis categorias e na seleção de séries, sem erro de console; o endpoint foi testado nos cinco intervalos e o botão 24 h fica bloqueado enquanto a cobertura é insuficiente.
- A aba Sistema foi validada em 1024×600 com 220 processos: 9 blocos de hardware, tabela completa, busca, filtros, ordenação, destaque dos maiores consumidores, rolagem preservada e atualização automática, sem erro de console e sem overflow de página. O inventário também foi conferido rolando até o fim da coluna.
- `/api/history` devolve só as séries pedidas e reduz o payload (alvo de 300–1440 pontos por série). O painel continua consultando `/api/live` a cada 1 s; o histórico é atualizado a cada 5 s (10 s em 1 h, 30 s em 24 h).
- Amostra do backend estável em ~39 ms (máx. 51 ms em 10 leituras), com WMI/SMART em cache e ping em thread própria. Nesta máquina, `/api/system` respondeu em ~0,5 s na primeira leitura (WMI) e `/api/processes` devolveu ~23 KB para 220 processos. O app ficou em ~73 MB de working set e ~3,6 % de um núcleo durante 10 s de medição; a tela reconsulta `/api/system` a cada 20 s e os processos a cada 2 s, enquanto o backend amostra processos a cada 1 s.
- O desfoque é o custo dominante; por isso o raio ficou em 6 px e existe o modo leve automático. A central de alertas usa painel opaco (sem blur) e rolagem interna para não competir com o restante da interface. Medir no tablet após o deploy: se o modo leve entrar, o layout continua legível (sem blur).
- A central de alertas foi validada em 1024×600 e 1024×505: 12 regras, três abas, rolagem, filtros por categoria, silenciamento global e por regra, disparo e resolução de temperatura, histerese, repetição e restauração dos padrões, sem erro de console. O painel principal e as cinco abas continuam funcionando com a central fechada; a página não apresentou overflow.
- A central de diagnóstico foi validada em 1024×600 e 1024×505: 15 achados sintéticos cobrindo CPU, GPU, hotspot, VRAM, RAM, discos, processos, rede, oscilação e limitação combinada; cada cartão exibiu problema, sensor, valor, condição, explicação, verificação e severidade. Marcar/reabrir, filtro de analisados, troca de período, estado vazio e recuperação de erro foram testados sem erro de console. A página não apresentou overflow; a lista rola internamente.
- O histórico local foi validado em 1024×600 e 1024×505: resumo, séries, alertas, período personalizado, comparação, retenção, rolagem e rodapé, sem erro de console e sem overflow de página. A persistência foi confirmada reiniciando o app (as amostras continuaram). A limpeza de retenção de 1 dia recortou uma amostra de 25 h e preservou a de 23 h; a configuração `config.json` permaneceu byte a byte igual. Os testes de consulta confirmaram médias, mínimos, máximos, picos e a série anterior. O teto de 256 MB é uma proteção de código; não foi preciso encher o disco para exercitá-lo.
- O Estúdio foi validado em 1024×600 e 1024×505: dez widgets, grade oculta/visível, presets de 2/3 colunas, espaçamento, encaixe, arraste, redimensionamento, setas do teclado, indicadores, ocultar/religar, auto-organizar, prévia escura e clara, seis temas, cores personalizadas e perfis independentes, sem erro de console e sem rolagem de página. A prévia ocupou o quadro 1024×600 e redesenhou CPU, GPU, RAM, memória, rede e temperaturas no tamanho exibido. Os testes de salvar/recarregar usaram um config de teste; o config real permaneceu intacto. Não foi medida a taxa de quadros no tablet físico; a recomendação continua sendo conferir o modo leve após o deploy.

## Rollback

```
git checkout baseline-auditoria -- SnoopView/www/index.html
```

A versão anterior também está em `Backups\SnoopView-backup-2026-12-06.zip`.

## Bandeja do Windows

O Snoop View é um app de bandeja (sem janela principal); o navegador do tablet não pode minimizar o app do PC. O botão de descanso cumpre o papel de “deixar fora do caminho” e a dica na tela lembra que o app continua na bandeja.

## Etapa 14 — Estúdio utilizável e painel nítido

### Arrastar, trocar e redimensionar sem adivinhar

- O editor agora sabe quantas células estão livres: `freeCells()` conta a área visível dos
  cartões e o selo ao lado de **Studio** mostra `N livres` ou **grade cheia**. A dica muda
  junto e o rodapé diz o que fazer quando as 72 células estão ocupadas.
- Arrastar para um lugar vazio move; soltar sobre um bloco **do mesmo tamanho** troca os dois;
  qualquer outra colisão devolve o bloco e explica o motivo, sem alterar o layout.
- O bloco selecionado ganhou **← ↑ ↓ →** além das setas do teclado. Os botões `−`/`+` têm
  27×27 px, ficam desabilitados quando o limite foi atingido e o canto de redimensionar passou
  a 34×34 px, com `touch-action:none` para o dedo não rolar a página no meio do gesto.
- Aumentar demais não “teleporta” mais o widget para longe: o editor recusa, mantém a posição
  e avisa. Diminuir abre espaço de verdade, e o contador de livres é atualizado na hora.
- O arraste usa ponteiro e, como reserva, `touchstart`; a flag `dragActive` impede que os dois
  caminhos iniciem dois movimentos no mesmo toque. O aviso de grade cheia só aparece depois
  que o arraste começou — um toque simples não dispara mais o aviso.

### Nitidez no tamanho real do tablet

- `fit()` passou a usar **CSS `zoom`** quando o navegador oferece suporte: o painel é
  desenhado em 1024×600 e ampliado/reduzido pelo próprio motor de layout, em vez de virar
  uma imagem esticada por `transform`. Em 1024×552 a escala ficou `0,92`, o `transform`
  ficou `none` e o quadro mediu 942,08×552 px, centralizado em left 41,39 px.
- O fallback por `transform: scale()` continua para navegador sem `zoom`; nesse caso o
  comportamento é o anterior.
- O fundo dos cartões escuros ficou mais sólido no ponto de partida, sem perder a faixa de
  transparência: a curva vai de `0,60` (quase opaco) a `0,20` no máximo do controle. Rótulos
  e tags ganharam contraste; o desfoque padrão caiu de 6 para 4 px, e quem já tem um valor
  salvo continua com o valor salvo.
- A fonte e as imagens continuam todas locais. Não entrou nenhuma URL externa, biblioteca ou
  fonte de CDN.

### Verificação medida

- Sintaxe: **7 scripts, 0 erros**.
- Em **1024×600** e **1024×552**, as sete telas abriram com `scrollWidth`/`scrollHeight`
  iguais à janela (painéis internos rolam dentro do próprio painel) e **0 erros de console**.
  Em 600 a barra de configurações mediu 415/415 px; em 552, 418/418 px, com as 13 seções
  presentes. O selo de sensores ficou `sensores 34/35 · 1 sem sensor`.
- Estúdio em 1024×600: 8 blocos, **72/72 células**, selo **grade cheia**. Selecionar o
  processador mostrou `col 1 · lin 1`; `−` levou de `[1,1,4,2]` para `[1,1,3,2]` e o selo
  para `2 livres`; a seta → levou para `[2,1,3,2]`, posição `col 2 · lin 1`.
- Arraste por toque: CPU `[1,1,4,2]` → `[3,1,4,2]` com troca de mesmo tamanho e nenhum erro.
  Puxar o canto por toque reduziu `[1,1,4,2]` → `[1,1,2,2]`. Soltar em cima dos gráficos
  manteve o layout e mostrou `posição ocupada — 0 células livres; use − para abrir espaço`.
- `www\config.json` real permaneceu com 6.989 B, SHA-256
  `2D8E70BCCAF4CE75BC79D3EF4B9B0521D40E9C0E1FEA9C8DE48C49F482649B99`, sem `.tmp`.
  O `config.json` da pasta portátil manteve SHA-256
  `15796F2AF2D85037DE8CBC5F3925385B2DD7CCC1ADDB015574294DADAEBE8050`.
- Build 2.6.0 / etapa 14: `SnoopView.exe` 186.368 B, SHA-256
  `94D4C715007CE78E15AC5CE87014A1500776C0CDE61180C5A39676342EBFC16A`; `www\index.html`
  557.021 B, SHA-256 `F245795BB4AB607BC3B5D2701DC71AAF24F0364BD3B1914F431235286027F9FD`.
- Portátil: ZIP com 35 entradas, 6.182.663 B, SHA-256
  `4367640B205F10AB61309327467ABD919780EDCD2B7E95913B87A3D61457E8D1`; o teste de fumaça
  do `SnoopView.exe` portátil respondeu `2.6.0` / `14` e serviu o painel com **0 erros de
  console**.

## Etapa 15 — acesso pelo tablet no menu da bandeja

### O que o menu faz

- O item **Acesso pelo tablet** mostra o estado real da regra de entrada TCP 8090:
  **liberado** quando existe uma regra ativa, ou **liberar…** quando não existe.
  A leitura usa a API `HNetCfg.FwPolicy2`; se ela não estiver disponível, o app consulta
  o `netsh` como reserva.
- Em **liberar…**, o app pede administrador uma única vez. A instância elevada é o próprio
  `SnoopView.exe` com `--tablet-access add`; ela não abre bandeja nem servidor, cria a regra
  e termina. Em **Remover liberação do tablet…**, o mesmo caminho apaga a regra.
- A regra nasce para **Domínio e Particular**, com ação Permitir, protocolo TCP e porta local
  8090. Se o Windows recusar essa lista de perfis, o app tenta `profile=any` e informa o
  resultado. O estado é conferido de novo depois da alteração, em vez de confiar no `netsh`.
- Se o usuário cancelar o UAC, o app não muda nada e mostra **“Liberação cancelada”**. Se a
  regra não puder ser criada, o balão diz que o painel continua só neste PC.

### Limites e transparência

- A etapa gerencia **firewall**, não a reserva de URL do HTTP.sys. Quando o app roda como
  administrador (caso desta máquina), o curinga `http://+:8090/` já funciona; sem
  administrador, ele continua atendendo no IP da rede e em 127.0.0.1, como antes.
- Não existe porta de entrada liberada por padrão no Windows; 80 e 443 também são filtradas.
  A regra é específica para a porta 8090 e para o perfil de rede, e pode ser removida pelo
  mesmo menu.
- O fluxo de UAC foi compilado e o caminho não elevado foi exercitado; o prompt real do
  Windows não foi aberto nesta validação porque a sessão já estava elevada. O cancelamento
  é tratado pelo código 1223 e não deixa a regra pela metade.

### Verificação medida

- `SnoopView.exe` **2.7.0 / etapa 15**, 193.536 B, SHA-256
  `66DBCE2F6284BA181D54B6FCB0D144D0334D74F8DB7AD04D1941F26800FC2718`.
- Chamada `--tablet-access remove`: a regra deixou de existir (`exists=False`) e o servidor
  continuou escutando em 8090. Chamada `--tablet-access add`: a regra voltou ativa, com
  perfis **Domínio,Particular**, TCP, porta 8090, ação Permitir.
- Depois de restaurar: `http://192.168.1.240:8090/` respondeu **200** com 557.021 B e
  `/api/live` respondeu **200**.
- As sete telas em **1024×600** e **1024×552** continuaram com a página do tamanho da janela
  e **0 erros de console**; a barra de configurações mediu 415/415 e 418/418 px, com 13 seções.
- `www\config.json` real permaneceu em 6.989 B, SHA-256
  `2D8E70BCCAF4CE75BC79D3EF4B9B0521D40E9C0E1FEA9C8DE48C49F482649B99`; o `config.json`
  portátil permaneceu em `15796F2AF2D85037DE8CBC5F3925385B2DD7CCC1ADDB015574294DADAEBE8050`.
- Portátil: ZIP com **35 entradas**, 6.187.007 B, SHA-256
  `E598416268BACF4E45BDFF8531EAFCF8F9F4C6C2F0DD17E052A5868F19A48A01`, com
  `history` vazio e sem CSV de teste. O `SnoopView.exe` portátil respondeu **2.7.0 / 15**
  e serviu o painel de 557.021 B; o `LEIA-ME.txt` mantém BOM `239,187,191` e 204 CRLF.

## Etapa 16 — som dos alertas, volume e teste

### O que o alerta agora faz

- Dez sons WAV acompanham o aplicativo em `www\sons` e são servidos pelo próprio servidor
  local (`audio/wav`, cache de um dia). Não há download, CDN ou URL externa: a política de
  conteúdo (CSP) ganhou `media-src 'self'` e nada mais.
- Nos ajustes, a seção **Alertas** ganhou **Som dos alertas**: ligar/desligar, um som para
  os avisos de atenção, um para os críticos (ambos com prévia ao escolher), volume de 0 a
  100% só dos alertas e os botões **testar aviso** e **testar crítico**. A mesma escolha
  pode ser restaurada em **Restaurar padrões → Sons dos alertas**.
- O som é disparado dentro da função de aviso (`toast`), então segue exatamente a mesma
  regra do aviso na tela: avisos desligados, prioridade abaixo do mínimo ou texto repetido
  dentro do intervalo não produzem som, e a central de alertas continua registrando tudo.
- A escolha e o volume ficam em `localStorage`, chave `sv.sounds.v1`, ao lado das regras dos
  alertas; o `config.json` não é tocado. Valores fora da faixa são corrigidos na leitura,
  e um identificador de som desconhecido volta ao padrão (Mensagem / Campainha / 55%).
- Áudio no Chrome exige gesto: o módulo arma um único ouvinte e libera o áudio no primeiro
  toque na tela, no `AudioContext` e no elemento; o primeiro **testar** já libera. Se a
  reprodução falhar, o rodapé diz o motivo do navegador em vez de fingir sucesso.

### Origem e licença dos sons

- Acervo **Larpea — notification sound effects**
  ([larpea.com/tools/notification-sound-effects](https://larpea.com/tools/notification-sound-effects)),
  declarado em `AudioObject`/schema.org com licença **CC0 1.0** (domínio público, sem
  atribuição obrigatória). Foram baixados os dez WAV do acervo; nada de som original do
  Windows, Android ou de um celular.
- Os dez arquivos medem 692.812 B no total, são PCM mono 44,1 kHz 16 bits e passaram por
  leitura de cabeçalho RIFF/WAVE antes de entrar no pacote.

### Verificação medida

- `SnoopView.exe` **2.8.0 / etapa 16**, 193.536 B, SHA-256
  `B8A5D9E37F160A7FD09ABC0CE8E992B6FA815382C159BD285A31290236C7AF88`; `www\index.html`
  567.050 B, SHA-256 `06DB88306027EEE91C89B75DA198EDCC5E690F05F8F91A4F2B67AE910DD78BEE`.
- Os oito blocos de script passaram na checagem de sintaxe (**8 scripts, 0 erros**).
- Oito páginas recarregadas via CDP mediram **0 erros de console**; as sete telas em
  **1024×600** e **1024×552** continuaram do tamanho da janela, com 13 seções nos ajustes e
  barra em 415/415 e 418/418 px.
- Reprodução verificada com instrumentação de `HTMLMediaElement.play` e de
  `AudioBufferSourceNode.start`: os **10 sons** tocaram (10 chamadas, uma por arquivo),
  o volume aplicado foi 0,8 ao pedir 80% e o `AudioContext` existente estava criado e
  retomado. O `audio.error` ficou 0 e nenhum arquivo pediu mais de uma tentativa.
- Som ligado ao aviso: um aviso de teste produziu o quadro na tela **e** a chamada de áudio
  (`/sons/text-ping.wav`, volume 0,55). O botão “mostrar um aviso de teste” continuou
  respondendo “aviso de teste enviado”.
- `GET /sons/text-ping.wav` respondeu **200**, `Content-Type: audio/wav`, 88.244 B,
  `Cache-Control: public, max-age=86400`.
- Ajustes não gravam o `config.json`: depois de tocar o som crítico pelo botão, o arquivo
  continuou com 6.989 B e SHA-256
  `2D8E70BCCAF4CE75BC79D3EF4B9B0521D40E9C0E1FEA9C8DE48C49F482649B99`, e o valor
  `notif` servido pela API seguiu `{"on":1,"min":"crit","dedupe":60}` (a cópia de
  trabalho usada no teste foi devolvida byte a byte).
- Portátil: exe, `index.html` e a pasta `www\sons` sincronizados (10 arquivos);
  `LEIA-ME.txt` com 16.998 B, BOM `239,187,191` e 224 CRLF.
- Portátil: ZIP com **44 entradas**, 6.712.936 B, SHA-256
  `1085633C04ED757B1BFB779E05D64F093E27EA75276D094DC746ECE80E07D848`, com `history`
  vazio e sem CSV de teste. A execução de fumaça do exe portátil também liberou o áudio:
  os alertas de teste do **Chromium** tocaram `/sons/pop.wav` e `/sons/calendar-bell.wav`
  na porta 8090 e a página servida saiu do pacote (6.986 B de config). O `config.json`
  portátil continuou em `15796F2AF2D85037DE8CBC5F3925385B2DD7CCC1ADDB015574294DADAEBE8050`.


## Etapa 17 — ajustes que não fogem da tela (e caminho do aplicativo)

### O que mudou

- `www\index.html`: o painel de ajustes (`.setpane`) e o rail de seções passam
  `overscroll-behavior:contain`, `touch-action:pan-y` e `overflow-anchor:none`; a lista
  nunca repassa o arrasto do dedo para a página.
- Novo vigia `keepScrolled()` em `SET.onView`: se a página por fora do painel rolar
  (dedo na borda, roda do mouse, gesto do sistema), a posição volta a zero na hora.
  Ele só lê e zera posição de rolagem; conteúdo, `config.json` e contratos de
  `/api/live` e `/api/history` continuam intactos.
- `App.cs`: versão **2.9.0 / etapa 17**. Nenhuma rota, JSON ou campo novo.

### Verificação medida

- Antes da correção, num navegador real (CDP): no tablet/`1024×600` o quadro fixo
  `#board` media 543×318 px e o painel de ajustes começava em y=0 com a página
  rolando 974 px — dava para arrastar o painel inteiro para fora da vista. Era isto
  a “página com erro”.
- Depois: `scrollHeight` da página = 0, o painel móvel mede 0 px de excedente, o
  quadro fica em 543×318 (idêntico ao `1024×600` escalado) e forçar `scrollTop` de
  fora volta a **0** em menos de 350 ms, com `paneTop` em 152 constante.
- Trocas de tela: **56 trocas, 0 erros de console**, página viva no fim.
- Ajustes → Aparência: 19 cliques (abas, 6 temas, claro/escuro, cor, brilho,
  transparência e cor vertical) e um **salvar** pela aba Aparência: painel continuou
  de pé, o servidor devolveu o tema salvo (`custom`, `dark`, brilho 90,
  transparência 40) e `/api/live` seguiu em 200.
- Sintaxe: **8 scripts, 0 erros**. `final-check` sem erro de console.
- `SnoopView.exe` **2.9.0 / etapa 17**, 193.536 B, SHA-256
  `D8FDE474C5037528C70710295F4804A8DE84EC1D9AC464E8ACE468413E118E8B`; servindo
  5241 B em `/api/live` e `"app":{"version":"2.9.0","stage":"17"}` em `/api/system`.
- `www\index.html`: 568.944 B, SHA-256
  `1DE952638589E96D85617D9268C21FFB20D3D1A9242260D6A3FBDBC87DE3716A`.
- `www\config.json` do usuário devolvido byte a byte: 6.989 B, SHA-256
  `2D8E70BCCAF4CE75BC79D3EF4B9B0521D40E9C0E1FEA9C8DE48C49F482649B99`
  (`notif` = `{"on":1,"min":"crit","dedupe":60}`).
- Portátil sincronizado: `SnoopView.exe` e `www\index.html` iguais; uma pasta
  `www\sons\sons` duplicada (10 WAV repetidos) saiu. ZIP com **44 entradas**,
  6.713.544 B, SHA-256
  `EE1C0FA52103951F3A748BA06BB10A347E43CA32EB65FD0DE2E356766F8B0461`, `history` vazio.
- Backup desta etapa: `Backups\index-2.8.0-etapa16-antes-correcao.html`,
  `Backups\SnoopView-2.8.0-etapa16-antes.exe`,
  `Backups\SnoopView-2.8.0-etapa16.exe`,
  `Backups\SnoopView-Portatil-etapa15.zip` e `Backups\SnoopView-2.7.0-etapa15\`.
- Caminho do aplicativo (sempre o mesmo):
  `C:\Users\xsnoo\OneDrive\Área de Trabalho\Tab3-SM-T211\SnoopView\SnoopView.exe`.
  Tablet: `http://192.168.1.240:8090/`.
## Etapa 18 — Estúdio, três idiomas, texto ajustável e ícone por cartão

### O que mudou

- `www\index.html`: o nome **Studio** virou **Estúdio** na aba do topo, na lista de seções,
  nos avisos e nas notas do painel. Nenhum identificador de código mudou (`syncStudio`,
  `#v4` e as classes `studio2` ficaram como estavam), então nada quebra.
- `www\index.html`: novo módulo global (primeiro `<script>` da página, 20.119 caracteres) com
  `t()`, os dicionários `EN` e `ES` indexados pelo texto em português, o idioma em
  `localStorage sv.lang.v1`, `applyLangDom()` e a API `SVN.setIcon`, `SVN.setFont`,
  `SVN.applyIcons`, `SVN.applyLabels`. A tradução é aplicada por `[data-t]` e por rótulos
  pintados em `paintLabels()`; `applyCfg()` termina chamando `paintLabels()` para o idioma
  sobreviver a qualquer recarga de dados.
- Idioma: português, inglês e espanhol. Troca na hora, sem recarregar: abas do topo, nomes e
  subtítulos dos cartões, títulos das 17 seções, títulos e subtítulos dos 23 cartões da central
  e abas/botões do Estúdio. O espanhol cai no inglês quando falta uma chave e, sem chave
  nenhuma, mostra o português.
- Texto: `--sv-fs` de **0,88 a 1,24**. Os botões − e + no cabeçalho andam de 4 em 4 e mostram
  o valor atual (100%); em Configurações → Texto há os atalhos 88%, 100%, 112% e 124%. O valor
  fica em `cfg.font`, vai para o `config.json` e por perfil.
- Ícone por cartão: `cfg.icon` guarda a escolha de cada um dos dez cartões; 18 desenhos em
  `ICON_PATH` mais “sem ícone”. O padrão é `DEFAULT_ICON` (cpu, mem, gpu, net, disk, proc,
  clock, temp, chart, bell). O ícone do cabeçalho (` .head .cic `) tem 21 px e cresce com
  `--sv-fs`; o termômetro da pílula de temperatura subiu para 13 px.
- Central de opções: Configurações agora abre em `#v8` com **17 seções** à esquerda e, na
  primeira (Opções), **23 cartões pequenos**. Cada cartão tem liga-desliga e “abrir”; desligado,
  o ajuste sai da central e a escolha guardada continua valendo. Os dez cartões do painel
  aparecem com o mesmo liga-desliga (`data-oeon` → `cfg.cards`).
- Texto da central e das seções: a base subiu (título do cartão 12,1 → 13 px, subtítulo
  9,2 → 9,9, botão 9,9 → 10,5, “abrir” 8,4 → 9,2, seção 10 → 10,8, subtítulo da seção
  7,4 → 8, título da página 14 → 15, lead 8,8 → 9,6) e agora tudo multiplica por `--sv-fs`,
  então o − / + do cabeçalho também aumenta a tela de configurações e o Estúdio.
- `App.cs`: versão **3.0.0 / etapa 18**. Nenhuma rota, JSON ou campo novo: `/api/live`,
  `/api/history`, `/api/config` e `/api/system` seguem com o mesmo contrato.

### Verificação medida

- Sintaxe: **9 scripts, 0 erros** (`check-syntax.js`), com o módulo global em 20.119
  caracteres e a página inteira em 626.562 B.
- Navegador real em `1024×600`: **10 cartões** no painel, **10 ícones** de cartão, **17**
  seções, **23** cartões na central, **10** liga-desligas, **108** botões de ícone (6 cartões × 18),
  **3** idiomas.
- Idioma, ida e volta: `en` → aba “panel” e rótulo “processor”; `pt` → aba “painel” e rótulo
  “processador”. Em `en`, `es` e `pt`, no texto em **124%**, os dez cartões ficaram com
  `overscroll` **0** e a página fechou em **1024×600** (nada cortado).
- Texto: em 100% a central mede título 13,0 px, subtítulo 9,9 px, botão 10,5 px, “abrir”
  9,2 px, seção 10,8 px e subtítulo 8,0 px; em 124% tudo cresce junto. A coluna das seções
  fecha em **407 px de conteúdo para 407 px de vista** nas duas pontas (sem rolagem) e nenhum
  título foi truncado (`bad: []`); a 124% ela fica 22 px mais larga e com 1 px a menos de
  respiro por linha para caber inteira.
- Todas as 17 seções abertas uma a uma: **0 px** de estouro horizontal; a lista de alertas é a
  única que rola na vertical (721 px), de propósito.
- Ícone: trocar `icon.gpu` para `bolt` muda o desenho no cabeçalho na hora, sobrevive ao
  recarregar e volta a `gpu` pelo mesmo caminho; “todos os cartões” aplica o mesmo desenho nos
  dez. Ao fim do teste o `config.json` voltou ao estado do usuário (`font` 1, `icon` no padrão,
  `cards.disk` 0, `cards.proc` 0).
- `/api/system`: `"app":{"version":"3.0.0","stage":"18"}`; `/api/live` 5.530 B e
  `/api/history` 11.561 B, os dois em 200, e a página em 200.
- `SnoopView.exe` **3.0.0 / etapa 18**, 193.536 B, SHA-256
  `E85499B50E946D17993BE540C9FADD31EC892912B38FB19471FEE3A2E6A2313D`; `www\index.html`
  626.562 B, SHA-256 `E5711908227775CAFF593C47ECA13991ECA6439D02C49D3BCB8AAEA529E7452A`.
- Portátil sincronizado (`SnoopView.exe` e `www\index.html` iguais), `LEIA-ME.txt` com a
  seção da etapa 18 e ZIP com **44 entradas**, 6.729.546 B, SHA-256
  `5D04928E2C002534C51F2624BA3826A465759016A2040609EFA6E0A4C3F32E21` (sem `www\sons\sons`).
- Backups: `Backups\SnoopView-2.9.0-etapa17.exe` (o anterior),
  `Backups\index-2.9.0-etapa17-antes-etapa18.html` (a página anterior),
  `Backups\SnoopView-3.0.0-etapa18.exe` e `Backups\index-3.0.0-etapa18.html` (os desta etapa).
- Versão portátil: 44 arquivos, **6.738.288 B**, SHA-256
  `A2F25CA14E59BFF33C5C0B3C0CAC3B31B4336575FE98B1E2152CB5D5A3DD9D05`.
- Caminho do aplicativo:
  `C:\Users\xsnoo\OneDrive\Área de Trabalho\Tab3-SM-T211\SnoopView\SnoopView.exe`.
  Tablet: `http://192.168.1.240:8090/`.

## Etapa 19 — abas em pílula, cards que trocam de lugar e temperatura maior

### O que mudou

- `www\index.html`, cabeçalho: a barra de abas saiu de dentro de `.status` e virou a segunda
  linha do `<header>` (`order:5; flex:0 0 auto; width:max-content; margin:1px auto 0`). Com
  sete abas, relógio, zoom e três botões, a linha única passava a precisar de 889 px em
  776 px disponíveis — o `.status` encolhia e a barra invadia o nome. Duas linhas resolvem
  sem apertar nenhum rótulo: o cabeçalho fecha em **63 px** (32 do título + 2 + 28 da faixa).
- Cada aba ganhou um desenho SVG de 12 px e um `<span class="vl">` com o rótulo; a ativa é
  preenchida com o gradiente ciano/azul e o desenho clareia. A faixa mede **497 px** em
  português e inglês (centrada em 263..760) e **528 px** em 124% (247..776).
- `.status` recebeu `flex:0 0 auto`, o `.brand` `min-width:0; overflow:hidden`, o subtítulo
  `text-overflow:ellipsis` e o `#host` um teto de 96 px: nada mais se cruza, e o que sobra
  aparece com reticências em vez de empurrar a linha.
- `applyLangDom()` troca só o texto de `.vl` e o `title`; antes escrevia `textContent` no
  botão inteiro e apagava o desenho ao trocar de idioma.
- Ícone de cartão (`renderIcons()`): o botão virou `<span class="tt">` + `<svg>` e a barra
  `<i>` que fazia o fundo saiu. A grade `.s8themegrid .ic186` ficou em coluna, desenho de
  18 px com traço 1,75, nome de 7,6 px em uma linha e o escolhido com anel ciano
  (`border-color` a 55% e brilho interno).
- Temperatura: `.temp` virou pílula `inline-flex` (fundo ciano a 6%, borda a 13%, raio 10 px)
  com termômetro de 14 px, valor em **19 px** (era 15), unidade 10,5 px e watts 10 px, tudo
  multiplicado por `--sv-fs`. No cartão de 2 colunas (`#c-gpu`) a pílula é compacta — 17 px,
  termômetro de 12 px, sem watts — e, em 124%, o anel cai para 60 px; era o único ponto em
  que o valor grande era cortado pela borda do cartão.
- Seta: o `v` do `.morebtn` virou `<svg>` de 13 px com traço 2,2 e cantos redondos;
  `.card.exp .morebtn svg` gira 180° ao abrir.
- Estúdio: `onUp()` ganhou troca de lugar. Sem card no caminho, o bloco pousa; com um card,
  tenta `cand = [start[0], start[1], ol[2], ol[3]]` em `freeAt2()` — a troca preserva o
  tamanho do outro; se não couber, `findFree2()` procura o primeiro vão do mesmo tamanho.
  Dois ou mais cards no caminho: recusa, o bloco volta e aparece o aviso, sem perder o layout.
- Rolagem: `SCROLLERS` passou a ser só `#app, #board`; `keepScrolled()` zera apenas
  `document.scrollingElement`, `body`, `#app` e `#board`; `bindScrollGuard()` protege
  `.setbody`, `.s8body` e `.setcard` (antes incluía `.setrail`, `.setpane` e `.s8pane`, e
  zerava a rolagem das listas — era isso que travava a rolagem dos ajustes).
- `#c-mem .body .col > * + *` ficou em 4 px e o spark em 26 px: a memória tem uma linha a
  mais e, com o cabeçalho 27 px mais alto, era o único cartão a estourar (161 > 159).
  Medido: coluna em 120/120 px a 100%, 122/122 a 88% e 115/115 a 124%.
- `App.cs`: **3.1.0 / etapa 19**. Nenhuma rota, JSON ou campo novo: `/api/live`,
  `/api/history`, `/api/config` e `/api/system` seguem com o mesmo contrato.

### Verificação medida

- Sintaxe: **9 scripts, 0 erros** (`check-syntax.js`); `www\index.html` com **635.237 B**.
- Rolagem dos ajustes com toque de verdade (`Input.dispatchTouchEvent`, 8 passos): a lista
  parou em **top 223** (antes da correção ficava em 3 — o vigia zerava a cada evento).
- Estúdio com toque de verdade: `net` saiu de `[1,5,4,2]` para `[3,5,4,2]` e `alerts` de
  `[5,5,4,2]` para `[1,5,4,2]`, os dois mantendo 4 × 2; o arrasto por ponteiro e a alça
  (puxada de −90 px) continuam funcionando.
- Zoom 88%, 100% e 124%: os dez cartões com estouro **0** (`bad: ok`) e a página fechando em
  **1024×600**; o cabeçalho fica em 63 px nas três pontas e a faixa de abas continua centrada.
- Idiomas: `pt` → painel|detalhes|sistema|estúdio|controles|diagnóstico|exportar;
  `en` → panel|details|system|studio|controls|diagnosis|export; `es` → panel|detalles|sistema|
  estudio|controles|diagnóstico|exportar — nos três, os sete SVG continuam no lugar.
- Sete telas abertas uma a uma com o console limpo: **0 erros**, nenhuma com corte lateral;
  o Estúdio fica 9 px acima do limite (a dica do rodapé), sem esconder o canvas.
- `/api/system`: `"app":{"version":"3.1.0","stage":"19"}`; `/api/live` 200 com 8.601 B,
  `/api/history` 200 com 41.605 B e a página 200 com 635.237 B.
- `SnoopView.exe` **3.1.0 / etapa 19**, 193.536 B, SHA-256
  `CEA193807F66EFFCBDE4CBD01CF8DD770E4F2AB65755BDA169E061FD8E03DC17`; `www\index.html`
  635.237 B, SHA-256 `9FAE89275CF1F35B3F7BA04A9E83BF54147BF4CE3FCD868CD21B7828E3C50D81`.
- Portátil sincronizado (`SnoopView.exe` e `www\index.html` iguais aos do app), `LEIA-ME.txt`
  com a seção da etapa 19 e ZIP com **44 entradas**, 6.732.332 B, SHA-256
  `B94EB019668AF46C27461BCFFB487C4BB782E7C44BBFAEE49125A4D429CDAB3E`.
- Backups: `Backups\SnoopView-3.0.0-etapa18.exe` e `Backups\index-3.0.0-etapa18.html`
  (os anteriores), `Backups\SnoopView-3.1.0-etapa19.exe` e
  `Backups\index-3.1.0-etapa19.html` (os desta etapa).
- Caminho do aplicativo:
  `C:\Users\xsnoo\OneDrive\Área de Trabalho\Tab3-SM-T211\SnoopView\SnoopView.exe`.
  Tablet: `http://192.168.1.240:8090/`.

## Etapa 20 — o tempo do PC em selo próprio, botão de doação e reinício da escuta

### O que mudou

- **Selo do tempo.** O `#liveUp` saiu do balão “ao vivo” e virou um balão próprio, antes
  dele, com a hora na frente: bolinha vermelha, `pc ligado`, chip com o tempo e
  `desde HH:MM`. O `uptime` continua vindo do `/api/live` (tempo do PC ligado) e a hora de
  ligar é calculada como `agora − uptime`, então nada novo precisou entrar no contrato.
- **Botão de doação** entre os dois balões, com um cartão suspenso desenhado com as mesmas
  peças dos cartões do painel (borda de 1 px, gradiente, raio 14, título em caixa alta).
  Abre/fecha por toque, fecha com Escape ou com toque fora; a chave e o link ficam em
  `DONATE` e as linhas aparecem só quando estão preenchidos.
- **“tablet” → “dispositivo”** no menu da bandeja, nas mensagens, no texto da regra de
  firewall e em 12 textos do painel (PT/EN/ES). Identificadores internos (`TabletUrl`,
  `TabletAccess`, `--tablet-access`) ficaram como estão: são só nomes de código.
- **Reiniciar servidor (porta ocupada)…** no menu, abaixo de “Remover liberação do
  dispositivo…”: `server.Stop()` → espera 350 ms → `server.Start()`, grava no
  `history\eventos.log` e mostra o resultado; se falhar, exibe o `LastError` e oferece
  listar quem está na porta com `netstat -ano`. No arranque, se a porta já estiver presa,
  aparece um balão avisando em vez de o painel ficar mudo.

### Medições (Chrome 158, janela de 1024×600, página real servida pelo app)

- Cabeçalho em **63 px** nas três escalas; `.status` com **663 px** de largura e borda
  direita em **1010 px** (não encosta na borda de 1024). Balões: `pc ligado` **184 px**,
  `doação` **88 px**, `ao vivo` **92 px** (antes eram 501 px com o tempo dentro).
- Cartão de doação: **296 × 132 px**, canto direito em **1010 px** e base em **182 px** —
  dentro da tela, sem corte; fecha com Escape (`hidden = true`) e reabre pelo botão.
- Idiomas: `pt` → `pc ligado`/`doação`; `en` → `pc on`/`donate`; `es` →
  `pc encendido`/`donar`; “desde” vira “since” e o resto do painel segue igual.
- Os 9 blocos de script passaram no `check-syntax.js` (**0 erros**) e as quatro execuções
  no navegador terminaram com **“no console errors”**. `/api/live` 200 com 8.436 B,
  `/api/system` com `"app":{"version":"3.2.0","stage":"20"}`.
- Tema claro: o cartão troca para branco (fundo `#fff` → `#f1f7fb`, título `#12303f`) e
  as linhas ficam legíveis; o balão do tempo mantém o vermelho suave.

### Arquivos

- `SnoopView.exe` **3.2.0 / etapa 20**, 196.096 B, SHA-256
  `740D0BEBF8BBC35E46440A5E5660C5ADD2B4A26C9759E521BE835EC169513D70`.
- `www\index.html` 645.346 B, SHA-256
  `FE9095657A18ABAF6E66A253D73C9FE3D8A696B511E22390B3DBCF119B68B135`.
- Caminho do aplicativo:
  `C:\Users\xsnoo\OneDrive\Área de Trabalho\Tab3-SM-T211\SnoopView\SnoopView.exe`.
  Tablet: `http://192.168.1.240:8090/`.

## Etapa 21 — o cartão de doação com QR, chave Pix e Discord

### O que mudou

- O botão **doação** do cabeçalho deixou de ser um cartão de três linhas e passou a abrir o
  **cartão de doação** igual ao dos outros apps do Snoop: título `APOIE O PROJETO`, texto
  curto, **QR do Pix** à esquerda, botão roxo **doar agora**, botão dourado **copiar código
  pix**, a linha da chave com `qualquer valor · obrigado!` e o botão **falar no discord**.
- O cartão é filho do `header`, mas com `position:absolute` logo abaixo dele: abre
  **centralizado** (centro em 512 px numa tela de 1024) e **flutua** por cima do painel —
  abrir e fechar não muda a altura do cabeçalho nem empurra a grade. `.dwrap[hidden]` volta
  a `display:none`.
- **QR sem internet e sem gerador em tempo de execução.** A matriz do QR (nível M, versão 2,
  33×33 com 4 módulos de margem clara) foi calculada uma vez com a biblioteca `qrcode` do
  Python e embutida no `index.html` como 33 strings de 0/1 (`QR_PIX`). O `drawQr` só
  transforma cada `1` num `<rect>` de um SVG `viewBox="0 0 100 100"` com
  `shape-rendering="crispEdges"` — 322 retângulos, o mesmo número de módulos pretos.
  Nada de CDN, nada de rede, nada de canvas.
- Chave, link e convite ficam em `DONATE`: `pix` (também o texto do QR), `url` (vazio
  copia a chave), `discord` (vazio esconde o botão) e `brcode`. O `drawQr` só desenha
  quando o texto é exatamente `DONATE.pix`; se a chave for trocada sem trocar a matriz, o QR
  não aparece — melhor sumir do que apontar para outra chave.
- **Copiar** usa `navigator.clipboard` quando existe e cai para o `textarea` +
  `document.execCommand('copy')` no HTTP simples do tablet. O botão que recebeu o toque vira
  `copiado!` por 1,6 s e volta ao desenho anterior (o innerHTML é guardado, então o coração
  do “doar agora” não some).
- Fechar: outro toque no botão, **Escape** ou toque fora. Em vez de só `pointerdown`, o
  código usa `pointerdown` quando `window.PointerEvent` existe e `mousedown` +
  `touchstart` quando não existe (webview antigo do tablet).
- Textos no dicionário do painel: `apoie o projeto`, o parágrafo, `doar agora`,
  `copiar código pix`, `chave`, `qualquer valor · obrigado!`, `falar no discord` e
  `copiado!` em PT, EN e ES.

### Medições (Chrome 158, página real servida pelo app, janela de 1024×600)

- Cabeçalho em **63 px** com o cartão aberto; cartão **330 × 244 px**, esquerda em **347 px**
  e centro em **512 px**, topo em **81 px** (logo abaixo da linha dos balões) e base em
  **325 px** — dentro da tela, sem corte. O painel continua começando em 81 px: o cartão
  flutua, não empurra.
- QR **104 × 104 px** (33 módulos), 322 `rect` no SVG = 322 módulos pretos na matriz.
- Escalas 88 %, 100 % e 124 %: o cartão tem tamanho em px fixos e fica em 330 × 244 nas três
  (a grade é que muda de escala, como antes).
- Tema claro: o cartão vira branco (`#ffffff` → `#f6f2ff`), título `#241a3d`, texto
  `#5f5478`, chave `#a86b00`; o QR continua preto no branco.
- Idiomas: `pt` → `apoie o projeto` / `doar agora` / `chave`; `en` → `support the
  project` / `give now` / `key`; `es` → `apoya el proyecto` / `donar ahora` /
  `clave`.
- Os 9 blocos de script passaram no `check-syntax.js` (**0 erros**); a página real rodou
  sem erro de console; `/api/live` 200 (6.261 B) e `/api/system` com
  `"app":{"version":"3.3.0","stage":"21"}`.

### Arquivos

- `SnoopView.exe` **3.3.0 / etapa 21**, 196.096 B, SHA-256
  `D6C8E385AA6C8F53F0D7AB52D0E07A79365D63B9C2EC5DC0FB29F60BCE950A49`.
- `www\index.html` 650.804 B, SHA-256
  `F9E1879A0BCF261D3CAE9388095A225D6F3BD47A15ACF15190B7F63C85D28498`.
- Cópias desta etapa: `Backups\SnoopView-3.2.0-etapa20.exe` (o exe anterior) e
  `Backups\index-3.3.0-etapa21.html`.
- Caminho do aplicativo:
  `C:\Users\xsnoo\OneDrive\Área de Trabalho\Tab3-SM-T211\SnoopView\SnoopView.exe`.
  Tablet: `http://192.168.1.240:8090/`.

## Etapa 22 — correções de uso (3.3.1)

### O que mudou

- **Salvar**: `saveCfg` passou a devolver `true`/`false`; o `panel()` do painel usa esse
  retorno para escolher entre “salvo no PC” e “não foi possível salvar”. Antes a promessa
  resolvia `undefined` e o aviso vermelho aparecia em toda alteração, mesmo com o POST
  `/api/config` respondendo `{"ok":true}`.
- **Estúdio**: o arraste calcula a célula pelo **centro** do bloco (não pelo canto), então
  soltar o card sobre outro encaixa e troca os dois de lugar. A escolha do alvo é pelo
  centro mais próximo quando o retângulo solto toca mais de um bloco; a troca direta usa o
  slot do alvo e devolve o alvo para o slot inicial. O editor ganhou um guarda de 15 s para
  não ficar preso se o `pointerup`/`touchend` se perder.
- **Central de alertas → Regras**: `renderRules()` usava `thrDisplay` e `saveRuleChange()`
  usava `fromDisp`, funções que existiam só no escopo da central de opções. As duas foram
  definidas também no escopo da central de alertas; as 12 regras voltam a renderizar com
  limite, severidade, histerese, espera, repetição, liga/desliga e silenciar.
- **Servidor**: o `HttpServer` agora registra no `eventos.log` a exceção que derruba o
  `GetContext()` (“escuta parou: …”) e a falha de abertura (“escuta: falha ao abrir …”), para
  diagnosticar a porta que ficava sem resposta.

### Testes

- `check-syntax.js`: 9 scripts, **0 erros**.
- Central de alertas no app real (`http://192.168.1.240:8090/`): **12 regras**; o “+” do
  limite passou de 85 para 86 e o valor sobreviveu ao re-render.
- Estúdio: arrastar CPU (1,1) até o centro da GPU (5,1) trocou os dois (`cpu=5,1`,
  `gpu=1,1`); o arraste para posição ocupada mostrou “posição ocupada — 0 células livres”.
- `/api/system` respondeu `{"app":{"version":"3.3.1","stage":"22"}}`; o POST
  `/api/config` respondeu `{"ok":true}`.
- O `config.json` do usuário foi restaurado do commit (os testes não deixam layout trocado).

### Arquivos

- `SnoopView.exe` **3.3.1 / etapa 22**, 196.096 B, SHA-256
  `15EAA99C353764890F730FA2CA56DFE7AD1283053938A2AEEDABEC574A442DE3`.
- `www\index.html` 652.481 B, SHA-256
  `D53D20679B6D42934A7ACF88625814C53BA6C80BF427AFF97FB6DD1AB88F0BF6`.
- Cópias: `Backups\SnoopView-3.3.0-etapa21.exe` e `Backups\index-3.3.1-etapa22.html`.
- `www\config.json` continua fora do commit (estado do usuário).

## Etapa 23 — Estúdio com movimento livre e fluido (3.3.2)

### O que mudou

- **A camada solta**: ao tocar num bloco do Estúdio ele sai da grade e vira uma camada
  absoluta (com `z-index` alto) *antes* de qualquer medida. O quadro segue o dedo px a px —
  sem pular de célula, sem travar no encaixe e sem voltar para o lugar antigo.
- **Posição e tamanho vêm da grade, não do retângulo pintado**: o navegador arredonda o
  `getBoundingClientRect()` em 1–2 px, o que fazia a célula alvo “desandar” e o cartão
  aparecer maior que o lugar dele. A camada nasce em `(coluna-1) * cw` por
  `(linha-1) * ch` e a largura/altura saem de `colunas * cw` / `linhas * ch`.
- **A célula alvo é calculada pelo estilo escrito no gesto** (`style.left`/`style.top`
  arredondados), e não pelo retângulo — a conta do gesto e a da solta falam a mesma língua.
- **A grade só é escrita na solta**: `cfg.layout[k]` recebe o lugar escolhido (antes, um
  `pousada` desatualizado devolvia o bloco para a célula inicial — o “trava e volta”).
- **Crescer/encolher pelo puxador**: o canto superior esquerdo fica preso e só o puxador
  segue o dedo, ao vivo. Se o tamanho pedido não couber, o bloco **encolhe coluna a coluna
  até caber** em vez de ficar parado (o próprio bloco não bloqueia o teste de área livre —
  `areaLivre` aceita agora o `k0` do bloco).
- **Sem perder o gesto**: o `pointerup` decide pelo tamanho que estava sendo mostrado
  (`viva`), nunca por um estado intermediário que apagava a mudança.
- **Marcas de camada em memória** (`foraAux`): pegar um bloco que estava por cima o
  levanta; o mapa é zerado a cada gesto novo, então nada “gruda” de uma sessão para outra.
- **Nada de efeito de hover** e nenhuma rota nova: `/api/live`, `/api/history` e o
  `config.json` continuam iguais.

### Testes

- `check-syntax.js`: 9 scripts, **0 erros**.
- Movimentos na página real servida pelo app (janela 1024×600): `charts` 1,101 → **99,101**
  (→ grade `[3,3,8,2]`) e de volta a **1,101** (`[1,3,8,2]`); `cpu` 1,1 → **99,1**
  (`[3,1,4,2]`); `mem` → **295,101** (`[7,3,4,2]`); `clock` **295,201** (`[7,5,4,2]`).
  Em todos os casos o bloco terminou visível e a linha de status mostrou
  “layout alterado - não salvo” ou “encaixado por cima do vizinho - não salvo”.
- Redimensionar: `charts` 391→**342** px (`[1,3,7,2]`), `cpu` 196→**98** px (`[1,1,2,2]`),
  `clock` 196→**147** px (`[9,5,3,2]`). Crescer sobre área ocupada ficou bloqueado e o bloco
  manteve o tamanho anterior — nenhum gesto “sumiu”.
- `/api/live` respondeu 200 com o payload normal depois de reiniciar o aplicativo.
- O `config.json` do usuário foi restaurado (os testes não deixam layout trocado).

### Arquivos

- `SnoopView.exe` **3.3.2 / etapa 23**, 196.096 B, SHA-256
  `304B703E680B7E2F712D37E34FCEEE81917FAE25799317F4466078D39A962AEF`.
- `www\index.html` 664.657 B, SHA-256
  `B8B668E694332F8C69B59E4A043FE1B1517D114B3595C43A55DDC30755BEB98D`.
- Cópias: `Backups\SnoopView-3.3.2-etapa23.exe` e `Backups\index-3.3.2-etapa23.html`.
- `www\config.json` continua fora do commit (estado do usuário).

### Publicação e catálogo (pós-Etapa 23)

- **GitHub:** o projeto foi para o repositório público `https://github.com/xsnoopx/SnoopView`
  (branch `master`), com o release `v3.3.2` levando `SnoopView.exe` (196.096 B) e
  `SnoopView-Portatil-3.3.2.zip` (6.743.447 B). Antes disso o repo local não tinha remote.
- **Snoop App's:** card novo em `snoop-apps-site/public/apps.js` (`id: "snoop-view"`),
  ícone `assets/app-snoop-view.png` (o `logo-mark.png` do próprio app), acento `#00d0ff`,
  ribbon NOVO, 15 recursos, 5 passos de instalação, 6 de uso e 5 dicas — no mesmo molde
  dos outros cards (abas, contadores, busca, modal e ordenação são automáticos).
  Download aponta para `releases/latest/download/SnoopView.exe` (repo público, sem proxy).
- Site publicado no Cloudflare Pages (`wrangler pages deploy public`, projeto `snoop-apps`)
  e conferido em https://snoop-apps.pages.dev/ — 10 apps, modal do Snoop View abrindo com
  5 parágrafos.
## Etapa 24 — porta liberada sem administrador (3.3.3)

### O que estava errado

O painel escuta pelo HTTP.sys (`HttpListener`), que só aceita a reserva da porta 8090
com administrador. Iniciado pelo item "Iniciar com o Windows" (chave `Run`, sem UAC),
o `Start()` era recusado com **Acesso negado** — mesmo com a porta livre, sem nada
escutando nela — e o aviso da bandeja culpava "outro programa na porta". O log de
09/12 mostrava `escuta: falha ao abrir (+): Acesso negado` a cada 10 s.

### O que mudou

- **`PortAccess`**: consulta `netsh http show urlacl`, cria a reserva de
  `http://+:8090/` para o usuário atual (com `Everyone` como reserva) e expõe
  `ApplyElevated()`, que abre o próprio app com `--port-access` e um único UAC.
- **Arranque**: se a escuta falhar com erro 5/10013 e a reserva não existir, o app
  pede a reserva uma vez, reabre a porta e segue sem administrador nos arranques
  seguintes.
- **Bandeja**: "Reiniciar servidor" detecta o erro de permissão (em vez de acusar
  outro programa) e oferece criar a reserva; "Acesso pelo dispositivo: liberar" agora
  cria a regra do firewall e a reserva da porta no mesmo UAC.
- `HttpServer` guarda `LastErrorCode`, então a mensagem distingue porta ocupada de
  permissão negada.

### Estado

- `SnoopView.exe` **3.3.3 / etapa 24**, 199.680 B, SHA-256 `6FE12D7E0600F192101A7E673186F3A86378498BE9ED18259AB236E8C693A187`
- Rodando sem administrador (iniciado pelo `explorer.exe`) escutando em `0.0.0.0:8090`.

## Etapa 25 — Estúdio que edita na grade cheia (3.4.0)

### O que estava errado

O layout padrão ocupa as 72 células da grade (12 × 6). O Estúdio, porém, só aceitava
mudança quando a área de destino estava **livre**:

- **Redimensionar** nunca acontecia — o bloco crescia durante o gesto e voltava ao
  tamanho antigo na solta, com o aviso "sem espaço".
- **Mover** entregava o bloco por cima do vizinho, marcado como "encaixado por cima".
  O cartão coberto sumia da vista e o toque passava a pegar o de cima: a impressão de
  que clicar no bloco matava o editor.
- Os botões **+** de largura/altura ficavam desabilitados e as setas respondiam
  "posição ocupada". Resultado: com a grade cheia, nada se mexia.

### O que mudou

- **`encaixarBloco`**: soltar um bloco em cima de outro troca os dois de lugar — quem
  estava no destino assume a vaga que ficou livre (quando o tamanho serve); se não
  servir, procura a célula livre mais próxima. Sem vaga nenhuma, o gesto volta inteiro,
  sem deixar bloco sobreposto.
- **`alargarBloco`**: crescer rouba a faixa do vizinho encostado na borda que cresceu
  (ele nunca fica menor que 2 × 2). É o que faz o + e o puxador funcionarem com a grade
  cheia.
- **`cabeCrescer`**: os botões + deixam de ficar desabilitados quando o vizinho pode
  ceder espaço.
- **Setas do MOVER** usam o mesmo arranjo do arraste.
- **Aviso explícito**: a troca aparece no aviso do aparelho ("trocou de lugar com placa
  de vídeo").
- **Toque**: o `touchmove` do gesto chama `preventDefault`, então a página não rola
  junto com o dedo e a grade não foge debaixo do bloco.

### Estado

- `SnoopView.exe` **3.4.0 / etapa 25**, 199.680 B, SHA-256 `E4F0AE99E0FB2730CB193F9027640CBF8A7C9F3BE10DD83969ED23F166C251C4`
- Painel em `http://192.168.1.240:8090/`, `cfg.layout` de teste restaurado (config.json sem alteração).

## Etapa 26 — o gesto no dedo (3.4.1)

### O que estava errado

O bloqueio do Estúdio no tablet não era a regra de espaço (etapa 25): era o próprio
gesto. No dedo, o Chrome manda `pointerdown` e logo depois `touchstart`. O
`touchstart` chamava `preventDefault()` para a página não rolar — e, com o toque
consumido, o Chrome **cancelava a sequência do ponteiro** (`pointercancel`). O
`pointercancel` estava amarrado ao fim do arraste: o gesto morria no primeiro instante.
O bloco nunca seguia o dedo, nada mudava na solta, e o único jeito de mexer era ocultar
o widget e ligá-lo de novo (o caminho que recoloca o bloco na grade).

### O que mudou

- O dedo entra pelo **motor de toque** (`touchstart`/`touchmove`/`touchend`), não pelo
  ponteiro. O `pointercancel` não encerra mais um gesto de toque.
- Se o navegador mandar só eventos de ponteiro, o mesmo gesto continua andando: o
  `pointermove` e o `pointerup` ficam como reserva, sem o `pointercancel`.
- O mouse segue no caminho de sempre (`pointermove`/`pointerup`), sem mudança.
- O `touchstart` continua impedindo a página de rolar durante o gesto.

### Estado

- `SnoopView.exe` **3.4.1 / etapa 26**, 199.680 B, SHA-256 `C911FE9E817019FEE6B1BB19D17AB6179AAE6C308DDC24BE88D38275A97CEC32`
- Testado no navegador: sequência real do dedo (`pointerdown` → `touchstart` →
  `pointercancel` → `touchmove` → `touchend`) troca os blocos; só ponteiro também; mouse
  também; puxador do canto encolhe e cresce pelo toque.

## Etapa 27 — o gesto fino e a troca de lugar na grade cheia (3.4.2)

### O que ainda travava

A etapa 26 acertou a entrega do toque, mas o Estúdio continuava recusando quase tudo. Dois
defeitos somados:

1. **O gesto andava de 2 em 2 células.** O `cfg.grid.snap` valia para o arraste, então num
   tablet de 1024 (célula de 49 px) um dedo que andava uma célula voltava para o mesmo
   lugar. Ajuste fino era impossível: o bloco seguia o dedo e voltava sozinho.
2. **A troca de lugar se perdia na conta.** `encaixarBloco` procurava a vaga antiga do
   bloco arrastado e testava com `freeAt(cand, v)` — mas o próprio bloco arrastado
   ocupava parte dessa vaga quando o gesto era menor que a largura dele. Resultado:
   soltar um bloco em cima de outro do mesmo tamanho, que é o caso normal da grade
   cheia, recusava a troca.

### O que mudou

- O arraste anda **sempre de célula em célula** (`passo = 1`). O encaixe do config
  continua mandando só no desenho da grade e nos encaixes automáticos.
- Soltar um bloco em cima de **outro do mesmo tamanho** troca os dois de retângulo, sem
  depender de sobra de espaço.
- Quando o vizinho precisa sair da frente: primeiro a vaga antiga (sem encostar no bloco
  arrastado), depois empurrão no sentido do gesto, depois a célula livre mais próxima.
- `sobreposto()`: nenhum arranjo pode terminar com dois blocos por cima. Se a conta
  falhar, a grade inteira volta como estava — nunca mais sobra um layout empilhado que
  travava todas as soltas seguintes.
- O Estúdio mostra a versão na linha de dica (`· v3.4.2`), dá para conferir no aparelho.

### Estado

- `SnoopView.exe` **3.4.2 / etapa 27**, SHA-256 `9EEC769218E89BF5755540953D7D9ACA2BA96222AD5915685966A811250A91C7`
- Testado com toque real (Chrome sem janela, 1024×600, emulação de dedo): trocas
  cruzadas entre cantos opostos da grade, movimento de uma célula, puxador encolhendo de
  4 para 2 colunas, e 24 gestos aleatórios sem nenhuma sobreposição.

## Etapa 28 — arrastar funciona em qualquer perfil (3.4.3)

### O que a troca de perfil revelou

Os perfis não guardam só quais cartões aparecem: guardam o **tamanho** de cada um. O perfil
`Completo`, por exemplo, usa quatro blocos de 3×3 e seis de 2×3. A partir da etapa 27 a troca
de lugar só aceitava blocos do **mesmo tamanho** — e a grade, cheia, não tinha sobra para
acomodar ninguém. Resultado: depois de trocar de perfil, toda solta caía em cima de um bloco
de tamanho diferente e era recusada com “não há espaço”. O editor parecia travado de novo.

### O que mudou

- A troca virou **troca de retângulo inteiro**: o bloco arrastado assume o retângulo do
  vizinho e o vizinho assume o retângulo que ficou vago — inclusive quando os tamanhos são
  diferentes. É sempre válido, porque os dois retângulos são disjuntos e o resto da grade não
  é tocado.
- A ordem continua sendo a mais discreta possível: primeiro o bloco fica onde o dedo soltou
  e o vizinho é acomodado (vaga, empurrão, célula livre); só quando não há espaço é que os
  dois trocam de lugar e, se preciso, de tamanho.
- O aviso diz o que aconteceu: “trocou de lugar com gráficos (tamanhos trocados)”.
- `sobreposto()` continua como peneira final: nenhum arranjo termina empilhado.

### Estado

- `SnoopView.exe` **3.4.3 / etapa 28**, SHA-256 `8B4AB805BB3DF2A93611C7F764308F59782320FFD4893DDD23101825C50E6B7F`
- Verificado com toque real em 1024×600 nos perfis **Padrão, Completo, Gaming, Minimalista**
  (arraste entre blocos de tamanhos diferentes, ida e volta), sem sobreposição e sem erro de
  JavaScript.

## Etapa 29 — atualização automática e um download só (3.4.4)

### O que estava acontecendo

O app era entregue como pasta portátil **e** como exe solto, e a pasta portátil não se
registrava na inicialização do Windows (o item do menu ficava desabilitado de propósito).
Quem usava a cópia extraída ficava sem abrir junto com o sistema e, pior, sem receber as
correções: não havia nenhum caminho automático para a versão nova chegar ao PC.

### O que mudou

- **Atualização automática** (`Updater.cs`): ao abrir, depois de 20 s, e a cada 6 h o app
  consulta `api.github.com/repos/xsnoopx/SnoopView/releases/latest`, compara a versão e, se
  houver uma nova, baixa `SnoopView.zip` para `%TEMP%\SnoopView-update\`, extrai e confere
  que o `SnoopView.exe` está lá. O estado aparece no menu da bandeja e na aba Sistema.
- **Instalar com um clique**: o menu ganha “Instalar <versão> e reiniciar…”. Ele escreve um
  `.cmd` que espera o app sair, faz `robocopy` dos arquivos novos por cima da pasta do app e
  reabre — `www\config.json`, `history` e `Backups` ficam de fora da cópia, então layout,
  perfis e histórico não são tocados.
- **Um download só**: o release passa a trazer apenas **`SnoopView.zip`** com o programa
  completo (exe, bibliotecas e a pasta `www`). A pasta `SnoopView-Portatil` e o zip paralelo
  saíram; o `LEIA-ME.txt` dentro do zip explica extrair, rodar e ligar a inicialização.
- **Iniciar com o Windows** deixou de ser bloqueado na cópia extraída: o item volta a
  funcionar em qualquer pasta (inclusive no modo portátil).
- Preferências novas em `history\app.txt`: `update=auto|off` e `checked=<data>`; o POST de
  configurações também aceita `autoUpdate`, e `/api/system` publica `app.update`.

### Estado

- `SnoopView.exe` **3.4.4 / etapa 29**, SHA-256 `C41CB512D38B6F7C59C95470D379DF841FCBCB59B2520789B4F8C5ACCC299FA2`
- Release `v3.4.4` com o único ativo `SnoopView.zip` (6.809.540 B).
- Verificado no app real: a checagem chega em `state: current`, grava `update=auto` e
  `checked=…` em `history\app.txt`, e a URL pública do zip baixa e extrai com
  `SnoopView.exe` + `www\index.html`.

## Etapa 30 — ESTÚDIO refeito do zero (3.4.5)

### O que estava acontecendo

Depois de trocar de perfil, o Estúdio ficava inerte: o arraste não começava, o bloco não
acompanhava o dedo e nada mudava na tela. O motor antigo prendia o gesto a listeners
ligados no momento em que cada bloco era desenhado e a um `dragActive` global que sobrava
de um gesto anterior; depois de um `buildCanvas()` (troca de perfil, aplicar, desfazer) os
blocos novos ficavam sem o listener. Com a grade cheia, o encaixe também desistia fácil: um
bloco maior caindo sobre dois menores não tinha para onde ir e o gesto era descartado em
silêncio.

### O que mudou

- **Um motor só, delegado no canvas** (`stLiga()` em `#stCanvas`, pasta `data-motor="30"`): um
  único par de listeners de `touchstart`/`pointerdown` no contêiner resolve o bloco pelo
  `closest('.cblk')`, então reconstruir a grade não deixa mais nenhum bloco surdo. O caminho
  de toque é escolhido por `'ontouchstart' in window`, com trava de 800 ms contra o `mousedown`
  sintético que o navegador dispara depois do toque.
- **Arraste com fantasma**: o bloco original fica no lugar e um retângulo tracejado
  (`div.cblk-ghost`) mostra o destino; o encaixe anda de célula em célula e nunca sai da
  grade.
- **Soltar em cima de outro bloco** (`encaixarBloco`) tenta, nesta ordem: área livre; troca
  direta de retângulo (funciona entre tamanhos diferentes); cadeia de retângulos quando o
  alvo cobre dois ou mais blocos; realocação dos cobertos para o buraco que sobrou e depois
  para qualquer vaga livre do mesmo tamanho; e, em último caso, o bloco encolhe só o
  suficiente para caber no canto apontado, com aviso na tela.
- **Redimensionar pelo canto** (`alargarBloco`): o tamanho pedido ocupa a área livre; se não
  couber, o vizinho encostado cede uma faixa (nunca abaixo de 2 × 2); se nem assim, o tamanho
  desce célula a célula. Quando nada muda, o app avisa em vez de ficar parado.
- **`cabeCrescer`** voltou a existir e usa a mesma conta, então os botões de ajuste fino do
  painel de ferramentas voltam a crescer e encolher sem sobrepor.
- **`syncStudio`** redesenha a grade sozinho quando o número de blocos desenhados não bate
  com o perfil ativo, o que conserta a troca de perfil feita com o Estúdio fechado.

### Estado

- `SnoopView.exe` **3.4.5 / etapa 30**, SHA-256 `0044CAA14307B9FBD1BFFC77C1213A9CDD507CCB17031E6A57BCFEDD07104D2C`
- Release `v3.4.5` com o único ativo `SnoopView.zip` (6.907.095 B, SHA-256 `A7F78F378CE1B80A09D79C377AD1260D8E952B0638AAF17A0506AFE7DA629504`).
- Verificado com toque real em 1024×600: em **Completo** (blocos 3 × 3 e 2 × 3 misturados)
  10/10 arrastes em cima do vizinho mais próximo trocam de lugar; **Gaming** 8/8,
  **Minimalista** 4/4, **Diagnóstico** 7/8, **Monitoramento térmico** 5/6 e **Padrão** 4/5
  (as falhas são grade lotada sem 2 × 2 livre, com aviso na tela). Redimensionar em
  **Completo** cresceu `gpu` de 3 para 4 colunas e o vizinho cedeu a faixa; troca de perfil
  dentro e fora do Estúdio seguida de arraste funcionou, sem erro de JavaScript.


## Etapa 31 — descanso com tempo escolhido (3.4.6)

### O que estava acontecendo

O descanso automático era `idleLimit = 15 * 60 * 1000` cravado no `index.html`: quinze minutos
sem toque e o painel caía na tela de descanso, sem nenhuma opção para mudar ou desligar. Como
o toque em qualquer lugar do painel reinicia a contagem, quem usa o tablet só para consultar
de vez em quando via a tela "apagar sozinha" e não achava onde corrigir.

### O que mudou

- **Preferência nova** `cfg.rest` (segundos; `0` = DESLIGADO, padrão `900`), validada por
  `restOk()` (mínimo 15 s, máximo 24 h), lida e gravada em `/api/config` e exposta em
  `SVN.rest()` / `SVN.setRest()`.
- **Seção "Descanso" na central de configurações** (`paneDesc`): liga-desliga
  *Descanso automático*, tempos prontos (1, 5, 15, 30 min e 1 hora), campo de **tempo
  personalizado** em minutos e segundos com o botão *aplicar*, o botão **DESLIGADO** e
  *testar a tela de descanso*. O cartão **descanso** também aparece na tela Opções.
- **Texto em três idiomas** (pt, en, es) para tudo o que a seção mostra.
- **O vigia de inatividade** relê a preferência a cada verificação: mudar o tempo vale na
  hora, sem recarregar a página, e com `0` ele simplesmente não entra mais sozinho.
  `SV2.idle()` e `SVN.idleLeft()` expõem o limite para depuração.
- **Por perfil, sem surpresa:** cada perfil guarda o seu tempo, mas trocar de perfil não
  religa o descanso que você desligou (`switchProfile` preserva `cfg.rest`).

### Estado

- `SnoopView.exe` **3.4.6 / etapa 31**, SHA-256 `D7F007DB2F76D0DF139FF419C46214CC4A12443840ACAE502E28CC0B1F545A39`.
- Release `v3.4.6` com o único ativo `SnoopView.zip` (6.908.140 B, SHA-256 `785C56E5A52B006ACF3326B2F479EC29A65F464A840187F48F0126CEE766A8E7`).
- Verificado no app real, com toque em 1024×600: os cinco tempos prontos, o personalizado
  (2 min 30 s → 150 s), o liga-desliga e o botão DESLIGADO gravam em `config.json`; com
  DESLIGADO e uma hora de ociosidade o descanso **não** entra depois do ciclo do vigia; com
  20 s ele **entra** sozinho; um toque sai e a contagem recomeça; o tempo fica após trocar de
  perfil; e o arraste do Estúdio (etapa 30) continua funcionando.

## Etapa 32 — importar perfis quando a lista está cheia (3.4.7)

### O que estava acontecendo

O teto de perfis é 12, mas a conferência somava os nomes do arquivo aos que já existiam: um perfil
repetido contava duas vezes. Importar 7 perfis num painel com 6 recusava com "o arquivo tem 7
perfis e só há 6 espaços" mesmo quando 6 dos 7 eram novos e cabiam — e a mensagem mandava excluir
um perfil sem explicar que nada seria apagado.

### O que mudou

- **`planImport(list)`** decide o destino de cada nome: `entrar` (nomes finais, com sufixo " (2)"
  se o arquivo repetir um nome), `tira` (perfis mais antigos que cedem o lugar, só quando o número
  de nomes novos passa das vagas livres: `novos − (MAXPROF − existe)`) e `repetidos` (nomes que
  já existem e entram por cima). Nada mais conta o mesmo nome duas vezes.
- **Uma const `MAXPROF = 12`** governa criar, duplicar, exportar, importar e carregar: o número
  aparece igual em toda mensagem.
- **Prévia honesta:** a caixa lista os perfis com widgets e tema, marca "troca o perfil que já
  existe aqui" nos repetidos e, quando alguém sai, avisa quem sai antes do toque. O botão de
  aplicar escreve a ação inteira ("importar 7 · tirar 5 · trocar 1").
- **Desfazer de verdade:** `applyImport` guarda em `lastImport` quem saiu, quem foi trocado (dados
  antigos), os nomes que entraram e a **ordem** da lista. O botão "cancelar" vira *desfazer
  importação* e `undoImportSwap()` repõe a lista exatamente como era — mesmos perfis, mesma ordem.
- **Estado da caixa sempre coerente:** depois de aplicar, a caixa nunca fica parecendo prévia
  pendente; quando nada foi tocado (tudo entrou em vaga livre) ela fecha e a mensagem confirma.
- **Contagem visível:** a aba Perfis mostra **"6 de 12"** no alto, com largura própria para o
  texto não encostar na borda do painel.

### O que foi testado no app real (toque CDP 1024×600 e arquivo de verdade)

- 6 perfis + arquivo com 7 (1 repetido): botão "importar 7 · trocar 1", entram todos, contador
  "12 de 12", sem remover ninguém; desfazer volta aos 6 originais.
- 12 perfis + arquivo com 7: a caixa lista os 6 que saem, aplica, sobram 12 (7 do arquivo + 5
  antigos); desfazer devolve os 12 originais **na ordem original**.
- Arquivo inválido: "arquivo recusado" com o motivo, botão de aplicar desligado e o botão de
  cancelar volta ao normal no próximo arquivo.
- Importar de novo depois de desfazer: funciona.

### Estado

- `SnoopView.exe` **3.4.7 / etapa 32**, SHA-256 `0BE7133F2E34CBB3877E34A47B55F96F8692A18707C04E26D6E71D974643E267`.
- Release `v3.4.7` com o único ativo `SnoopView.zip` (6.901.735 B, SHA-256 `3233F52788ACB157544D7021AC7124635DDECA122E3DE65D7734FEDD6A1A8BBE`).
- `/api/system` no app em execução: `{"version":"3.4.7","stage":"32"}` e o verificador de
  atualização lendo `latest: 3.4.7` com estado `current`.

## Etapa 33 — descanso com uso, temperatura e memória livre (3.4.8)

Pedido: na tela de descanso, CPU e GPU com **uso e temperatura** e a memória com **uso e livre**.
O usuário pediu exemplos antes; foram entregues três maquetes em tamanho real (1024×600) com
leituras ao vivo do próprio PC, e a escolhida foi a **A — três colunas**.

### O que mudou

- `#rest .rmetrics`: três colunas de 230 px. Cada uma tem o nome da peça, um anel SVG de 104 px
  com o uso em % dentro e, embaixo, a segunda leitura:
  - processador: temperatura (pílula âmbar; vermelha a partir de 80 °C);
  - vídeo: temperatura (mesma regra);
  - memória: quanto está livre (pílula neutra, ex. "15,6 GB livre").
- `paintRest()` foi dividido em `paintRest`, `restPct`, `restRing`, `restTemp` e `restBytes`,
  para cada valor ter uma regra só.
- Anel: `stroke-dasharray`/`stroke-dashoffset` calculados sobre o raio 46 (circunferência 289,0).
  Nada de `conic-gradient` — o navegador do tablet antigo não tem.
- Uso quase zero (0 < x < 2%): o anel mostra um risco mínimo e o número fica em tom fraco,
  em vez de sumir. Zero aparece como zero.
- Sensor ausente (≤ 0 ou não numérico): a pílula de temperatura fica escondida por
  `visibility` (não `display`, para a coluna não pular) e o texto vira "—".
- Temperatura respeita °C/°F de Configurações (`SVU.tempVal` + `SVU.tempUnit`).
- Rótulos com `data-t`, então seguem o idioma: processador/processor/procesador,
  uso/usage/uso, livre/free/libre e vídeo/video/vídeo.
- `restBytes` formata em GB com uma casa ("15,6 GB"), evitando número que pula de tamanho.
- Sem efeito de hover: só o toque para voltar que já existia.

### Erro encontrado no caminho

O primeiro `paintRest` chamou `bytesTxt()`, que existe em **outro** IIFE (linha ~6812). O painel
mostrava "livre: —" e o console registrava `ReferenceError: bytesTxt is not defined`. Corrigido
com um formatador local no escopo do descanso (`restBytes`).

### Verificação

- Chrome headless em 1024×600, toque real via `Input.dispatchTouchEvent` no botão de descanso.
- Estado real do PC: CPU 65% / 50 °C, GPU 5% / 47 °C, memória 51% / 15,6 GB livre; anéis
  99,9 / 275,6 / 140,9 de dashoffset (coerentes com 65% / 5% / 51%).
- Caso quente injetado pelo caminho de dados do painel: 100% / 65% / 88%, 92 °C e 87 °C,
  pílulas com a classe `hot` (vermelhas), memória "3,8 GB livre".
- Sem estouro: `#rest` mede 1024×590, o mesmo que a tela inteira disponível.
- Idiomas pt / en / es conferidos no descanso aberto: rótulos trocam corretamente.
- Toque na tela volta ao painel (aba ativa continua com 7 abas) e o app segue na bandeja.
- Console sem erros depois da correção.

### Estado

- `SnoopView.exe` **3.4.8 / etapa 33**, SHA-256 `D564F2BF79ACAD296A579A2B04F1E9DE3952A5E69CD3A25134FF3B38A1D64628`.
- Release `v3.4.8` com o único ativo `SnoopView.zip` (6.894.911 B, 65 entradas, SHA-256
  `247C53C586701107A1FE703E7D60B0586FD26E3BE3276CEBB359940EE1303330`), conferido por download.
- `/api/system` no app em execução: `{"version":"3.4.8","stage":"33"}`, verificador de
  atualização em `state: current`, `latest: 3.4.8`.
- Zip sem `config.json`, sem `history\` e sem as páginas `exemplos-descanso*.html` (que ficam só
  como maquete, no repositório).
