# Snoop View 2.0 — Etapa 01: redesenho visual

Redesenho completo da interface (glassmorphism premium / HUD) mantendo o contrato de dados e as cinco telas.
O `App.cs` não foi alterado: a entrega é 100% `www\index.html` (CSS + um módulo `SV2` de comportamento).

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

## Comportamento

- **Alertas**: limites de CPU 88 °C, GPU 90 °C, RAM 93 %, disco 96 % e disco 60 °C; aviso em 78/80/85/90/50. Máximo de 2 avisos simultâneos, saída automática em 7 s, aviso de normalização após 8 amostras boas.
- **Modo descanso**: botão de lua no cabeçalho (ou 15 min sem toque no painel) troca a tela por relógio grande + CPU/GPU/RAM. Qualquer toque volta. O painel só entra sozinho quando o painel está visível.
- **Tela cheia**: botão no cabeçalho ou tecla `F`; `Esc` sai. O ícone muda de estado.
- **Modo leve**: se o navegador ficar abaixo de 28 fps por 4 janelas (depois dos primeiros 9 s), `body.lite` remove o desfoque e sobe a opacidade — garante fluidez em GPUs fracas sem perder o layout.
- **Sem conexão**: tela opaca com ícone, mensagem e indicador girando; a última leitura continua congelada por baixo.

## Compatibilidade

- Alvo real: Chrome 81 no Android 4.4.2 (SM-T211). Sem `flex gap`, `inset`, `aspect-ratio`; desfoque limitado a 6 px (mesmo custo da v1); nenhuma fonte ou imagem externa.
- `config.json` não é tocado: colunas, paleta, `proc` desligado e o layout largo atual continuam valendo.

## Desempenho

- Captura e testes em Chrome headless (SwiftShader): 5 abas sem erros de console, sem overflow em 1024×600, 1024×505 e 1024×480.
- O desfoque é o custo dominante; por isso o raio ficou em 6 px e existe o modo leve automático. Medir no tablet após o deploy: se o modo leve entrar, o layout continua legível (sem blur).

## Rollback

```
git checkout baseline-auditoria -- SnoopView/www/index.html
```

A versão anterior também está em `Backups\SnoopView-backup-2026-12-06.zip`.

## Bandeja do Windows

O Snoop View é um app de bandeja (sem janela principal); o navegador do tablet não pode minimizar o app do PC. O botão de descanso cumpre o papel de “deixar fora do caminho” e a dica na tela lembra que o app continua na bandeja.
