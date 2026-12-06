# Snoop View 2.0 — Etapas 01 e 02

Redesenho completo da interface (glassmorphism premium / HUD) mantendo o contrato de dados e as cinco telas.
A Etapa 01 foi 100% `www\index.html` (CSS + módulo `SV2`). A Etapa 02 estendeu o `App.cs` com sensores novos e ligou cada cartão a uma ficha de detalhes ao vivo.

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

## Compatibilidade

- Alvo real: Chrome 81 no Android 4.4.2 (SM-T211). Sem `flex gap`, `inset`, `aspect-ratio`; desfoque limitado a 6 px (mesmo custo da v1); nenhuma fonte ou imagem externa.
- Backend em .NET Framework 4.8.1; o CSV/JSON de `/api/live` só ganhou campos, nenhum nome antigo foi removido.
- `config.json` não é tocado: colunas, paleta, `proc` desligado e o layout largo atual continuam valendo. O painel lê `diskSel` antigo sem migração.

## Desempenho

- Captura e testes em Chrome headless (SwiftShader): 5 abas sem erros de console, sem overflow em 1024×600, 1024×505 e 1024×480; fichas e expansões testadas nas três alturas.
- Amostra do backend estável em ~39 ms (máx. 51 ms em 10 leituras), com WMI/SMART em cache e ping em thread própria.
- O desfoque é o custo dominante; por isso o raio ficou em 6 px e existe o modo leve automático. Medir no tablet após o deploy: se o modo leve entrar, o layout continua legível (sem blur).

## Rollback

```
git checkout baseline-auditoria -- SnoopView/www/index.html
```

A versão anterior também está em `Backups\SnoopView-backup-2026-12-06.zip`.

## Bandeja do Windows

O Snoop View é um app de bandeja (sem janela principal); o navegador do tablet não pode minimizar o app do PC. O botão de descanso cumpre o papel de “deixar fora do caminho” e a dica na tela lembra que o app continua na bandeja.
