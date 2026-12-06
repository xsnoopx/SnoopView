# Snoop View 2.0 — Etapa 00: auditoria técnica e inventário

> Baseline: commit `d0aac8c` (tag `baseline-auditoria`) + `Backups\SnoopView-backup-2026-12-06.zip`.
> Data da auditoria: 06/12/2026 · máquina `XSNOOPX` (Windows 11 Pro, Ryzen 7 5700X3D, RX 6750 XT).
> Nada de estrutural foi alterado nesta etapa: só foi criado o repositório Git, o backup e este relatório.

## 1. Veredito

O Snoop View **não deve ser reconstruído**. Ele já é um produto coerente, pequeno e sem dependências de internet:
um executável C# de 51 KB, 30 DLLs de sensores, uma página HTML/CSS/JS de 77 KB e um contrato JSON estável.
O caminho para o 2.0 é **evoluir por dentro** (design system + dados + diagnóstico + segurança), mantendo o contrato,
o modo portátil, o deck e todas as telas. Reconstruir jogaria fora 15 itens que hoje funcionam e são difíceis de refazer
(leitura de temperatura via PawnIO, ranking de processos, layout arrastável, fallback de rede).

**Estado atual: saudável e em uso.** Amostra em ~52 ms, payload de 4,9 KB/s, 72 MB de RAM e 9,2 s de CPU acumulada desde que subiu.

## 2. O que o app é, de fato

| Item | Realidade medida |
|---|---|
| Linguagem / runtime | C# 5 compilado com `csc.exe` do .NET Framework; roda em .NET 4.8.1 (release 534296) |
| UI do PC | WinForms **apenas** para a bandeja (`NotifyIcon`) e um `Timer` de 1 s; não existe janela principal |
| Servidor | `System.Net.HttpListener` embutido na porta **8090**; sem IIS, sem Node, sem Electron |
| UI do tablet | `www/index.html` estático: HTML + CSS + JS “vanilla”, canvas 1024×600 escalado por `transform: scale()` |
| Sensores | PDH (`pdh.dll`), `GlobalMemoryStatusEx`, `NetworkInterface`, WMI, LibreHardwareMonitor 0.9.6 + driver PawnIO |
| Tempo real | O PC empurra `GET /api/live` a cada 1 s; o navegador só faz *polling* (não há WebSocket/SSE) |
| Persistência | Um único `www\config.json` (240 B), gravado pelo botão “salvar no PC” do Studio |
| Internet | **Nenhuma dependência**. Fontes do sistema, nenhum CDN, nenhuma telemetria |
| Instalação | Pasta copiada + atalho; início automático via `HKCU\...\Run\SnoopView`; versão portátil por `portatil.flag` |

## 3. Arquitetura e fluxo

```
Timer 1s (thread de UI)                         HttpListener :8090
   └─ Sampler.Sample()  ~52 ms                   ├─ GET  /            → www\index.html (76.765 B)
        ├─ PdhCounter  (CPU/GPU/freq/disco)      ├─ GET  /api/live    → Snapshot.ToJson (4.991 B)
        ├─ MemInfo, rede, uptime                 ├─ GET  /api/config  → www\config.json
        ├─ Temps.Read  (LHM/PawnIO/MAHM)         ├─ POST /api/config  → grava corpo cru
        ├─ Disks.Read  (DriveInfo/WMI/LHM)       └─ POST /api/action  → Deck.Run (allowlist fechada)
        └─ TopProcesses (8)                            │
   Metrics.Last + históricos (90 amostras)             ▼
                                            Chrome 81 do tablet: poll 1s → render DOM/canvas
```

Arquivos-chave (linhas em `SnoopView/App.cs`, 1.415 linhas):

| Bloco | Linhas | Papel |
|---|---|---|
| `Program` / `TrayApp` | 18–27, 1183–1269 | bandeja, menu, timer, porta, URL do tablet |
| `Metrics` / `DiskStat` | 34–67 | modelo que vira JSON |
| `Disks` | 70–253 | letras, rótulos, modelos (WMI), IO e temperatura |
| `PdhCounter` | 255–400 | uma consulta PDH com 5 contadores |
| `MemInfo` / `UpTime` | 402–426 | RAM e tempo ligado |
| `Temps` / `ReadLhm` / `PawnIo` | 428–702, 1309–1381 | temperaturas e driver |
| `Sampler` | 704–851 | orquestra a amostra e os históricos |
| `HttpServer` | 853–1011 | rotas, fallback de prefixos, `Ensure()` por IP |
| `Deck` | 1013–1060 | 9 ações locais |
| `SysInfo` / `Snapshot` | 1062–1181 | WMI estático e serialização JSON manual |
| `Autostart` / `Portable` | 1297–1307, 1383–1414 | Run key e modo portátil |

## 4. Como cada número é coletado (verificado no código, não presumido)

| Dado | Fonte real | Observações |
|---|---|---|
| CPU % por núcleo / total | PDH `\Processor(*)\% Processor Time` | média simples dos 16 threads; pega por `ReadCpu` (l.299) |
| Clock da CPU | PDH `\Processor Information(_Total)\% Processor Performance` × `~MHz` do registro | base 3200 MHz |
| GPU % | PDH `\GPU Engine(*)\Utilization Percentage`, só `engtype_3D` | **soma todas as instâncias 3D** de todos os processos; teto 100 |
| Processo que usa a GPU | PID extraído do nome da instância PDH → `Process.GetProcessById` | mostra 1 nome no cartão |
| RAM | `GlobalMemoryStatusEx` (`kernel32`) | total/usado/% |
| Rede | `NetworkInterface.GetIPStatistics()`, delta por tempo | escolhe a interface “Up” de maior velocidade |
| IO de disco | PDH `\PhysicalDisk(_Total)\Disk Read/Write Bytes/sec` | agregado + por letra via `\LogicalDisk(*)` |
| Discos / espaço | `DriveInfo.GetDrives()` (Fixed + Removable) | rótulo: WMI `Win32_LogicalDisk` + volume label |
| Modelo do disco | WMI `Win32_DiskDrive` → partição → volume | cache de 300 s |
| Temperatura CPU/GPU/discos | LibreHardwareMonitor 0.9.6 por **reflexão** + PawnIO 2.2.0 | fallback MSI Afterburner (MAHM) para watts/ventoinha |
| Processos top 8 | `Process.TotalProcessorTime` delta / núcleos | memória via `WorkingSet64` |
| Uptime | `Environment.TickCount` | **estoura (negativo) após 49,7 dias** |
| Nome da CPU/GPU/OS/MAC/IP | WMI (`Win32_Processor`, `Win32_VideoController`, …) | uma vez no start |

## 5. Contrato HTTP (o que a versão 2.0 não pode quebrar)

```
GET  /                → index.html, Cache-Control: no-store
GET  /api/live        → ~4,9 KB JSON, sem Content-Length (chunked), sem gzip
GET  /api/config      → config.json (240 B)
POST /api/config      → grava o corpo literal (limite 64 KB), sem validar
POST /api/action      → {"cmd":"..."} → {"ok":true|false} (allowlist: 9 comandos)
GET  /qualquer-arquivo→ estático dentro de www\ (404 se não existir; 403 em traversal)
```

Topo do JSON: `host, uptime, cpu{total,mhz,cores[16]}, mem{percent,used,total}, info{cpu,gpu,os,disk,ip,mac},
gpu{percent,items,top,topval,ms,name}, temp{cpu,gpu,hot,cpupw,gpupw,fan,src},
net{down,up,iface}, disk{read,write,used,total,name}, disks[], top[[nome,cpu,ram]×8], history{cpu,mem,gpu,net,tcp,tgp}`.

## 6. Interface e personalização

**Telas (5):** painel · detalhes · sistema · studio · controles.
**Componentes reutilizáveis:** `card` (vidro + linha de acento), `ring` (trilho + arco), `bar`, `sparkline` (canvas),
`coresGrid` (16 mini-barras), `drow` (disco), `proc` (processo), `kv`, `chip`, `seg`, `dtile` (deck), `canvas` do studio.

**Studio:** grade 12×6 (`.studio`), arrastar e redimensionar com snap, 6 cartões ligáveis, 2 ou 3 colunas,
4 paletas (neon, fogo, gelo, roxo), escolha de disco (`*` = todos), extras (gráficos/temperaturas/relógio) e
“salvar no PC”. O `cfg` tem `cols, pal, sparks, temps, clock, diskSel, cards{6}, layout{6×[x,y,w,h]}`.
Hoje o config está em `pal=gelo`, `diskSel=*`, `proc` desligado e blocos largos — ou seja, **o usuário está usando** e
esse estado precisa ser respeitado (migração de config, não reset).

**Tema atual:** fundo #05080f + aurora em gradientes, cartões com gradiente branco 7%→1%, `backdrop-filter: blur(6px)`,
borda 1 px branca 9%, sombra 34 px e fio de acento no topo. É um “glass” embrionário, sem tokens nem hierarquia de camadas.

## 7. Dependências e licenças

| Dependência | Versão / origem | Licença |
|---|---|---|
| .NET Framework | 4.8.1 (já no Windows) | Microsoft |
| LibreHardwareMonitorLib + HidSharp, DiskInfoToolkit, BlackSharp.Core, RAMSPDToolkit-NDD, System.* | 0.9.6 / net472 (pacote offline) | MPL-2.0 / MIT / Apache conforme NOTICE |
| PawnIO | 2.2.0, driver assinado | GPL-2.0 (livre) |
| MSI Afterburner | opcional, só se estiver aberto | freeware |
| Chrome do tablet | 81 (Android 4.4.2) | Google |

Sem npm, sem NuGet em tempo de build, sem auto-update. O `.exe.config` só existe para *binding redirects* das DLLs.

## 8. Testes executados nesta auditoria

| Teste | Resultado |
|---|---|
| `GET /api/live` | 200, 4.991 B, 141 ms na 1ª chamada, `no-store`, sem gzip |
| `GET /` | 200, 76.765 B, `text/html; charset=utf-8` |
| `GET /nada.html` | 404 |
| `GET /../App.cs` e `/ %2e%2e/App.cs` | 404 / 403 (traversal bloqueado pelo HttpListener) |
| `POST /api/action {"cmd":"xyz"}` | `{"ok":false}` |
| `POST /api/action {"cmd":"mute"}` | `{"ok":true}` (volume mudo do PC) |
| Amostra | 51,6 ms; 16 núcleos; CPU 44,1 °C; GPU 49/52 °C; discos 39/37/40 °C; `src=lhm` |
| Processo | 72 MB RAM, 15 threads, 9,2 s de CPU acumulada desde o start |
| Versão do exe | `0.0.0.0` (sem versionamento — corrigir no 2.0) |

## 9. Inventário

### 9.1 PRESERVAR (não tocar na lógica; pode ganhar pele nova)

| ID | Item | Por quê |
|---|---|---|
| P01 | Coleta PDH de CPU, clock, GPU, IO | barata e estável (~50 ms); é o coração |
| P02 | Temperaturas LHM + PawnIO com fallback Afterburner | resolveu o maior problema do projeto |
| P03 | Leituras de RAM, rede e discos (incl. SMART/labels) | funcionam e têm casos de borda já tratados |
| P04 | Top 8 processos com CPU e memória | útil e barato |
| P05 | Contrato `/api/live` e `/api/config` | é o que o tablet consome; mudanças só aditivas |
| P06 | HttpListener + fallback de prefixos + `Ensure()` por troca de IP | é o que faz funcionar sem administrador |
| P07 | As 5 telas e todos os cartões/gráficos | base visual a ser refinada, não descartada |
| P08 | Studio 12×6, arrastar/redimensionar, paletas, `diskSel`, extras | diferencial do produto |
| P09 | Deck de 9 ações com allowlist fechada | segurança por design |
| P10 | Bandeja completa (abrir, copiar endereço, autostart, instalar driver, sair) | operação diária |
| P11 | Modo portátil (`portatil.flag`, pasta, zip, LEIA-ME) | pedido explícito do usuário |
| P12 | Backup zip + Git com tag de baseline | recuperação |

### 9.2 MELHORAR (existe, mas tem dívida)

| ID | Item | Problema real | Ação proposta |
|---|---|---|---|
| M01 | Visual | vidro raso, sem tokens, contraste irregular em 8,5–10 px | design system glass com camadas, escala tipográfica e tokens |
| M02 | Config | POST grava corpo cru; JSON inválido quebra a tela; sem backup | validar schema, gravar em `.tmp` + rename, manter `.bak`, versão no arquivo |
| M03 | Erros | `catch {}` em quase tudo; falha de sensor fica invisível | log rotativo em `%LOCALAPPDATA%` + `/api/diag` |
| M04 | Amostragem | roda no `Timer` da thread de UI; picos de SMART podem travar a bandeja | thread dedicada com fila; medir p95 |
| M05 | Payload | 5 KB/s sem gzip, sem `ETag`, sem `Content-Length` | gzip + `ETag`/304 + `Content-Length` quando possível |
| M06 | GPU % | soma todas as instâncias `engtype_3D` (infla com vários apps) | escolher engine dominante ou média ponderada |
| M07 | Uptime | `Environment.TickCount` estoura em 49,7 dias | `GetTickCount64` |
| M08 | Polling | 1 Hz mesmo com a tela do tablet apagada/aba oculta | `visibilitychange` + intervalo adaptativo |
| M09 | Discos | temperatura só a cada 30 s, sem indicar idade do dado | mostrar “há Xs” ou esmaecer valor velho |
| M10 | Rede | escolhe adaptador por velocidade (VPN/virtual pode ganhar) | preferir rota padrão / interface com gateway |
| M11 | Diagnóstico | não há tela que diga qual fonte está ativa e por quê | página Sistema → bloco “Sensores” com LHM/PDH/PawnIO |
| M12 | Versão | exe 0.0.0.0, sem versão na UI | versionar `2.0.x` no exe, no JSON e no rodapé |
| M13 | Docs | GUIA + BUILD + LEIA-ME se sobrepõem | consolidar em `docs/` |
| M14 | Config portátil | sem exportar/importar entre PCs | botões exportar/importar JSON |

### 9.3 IMPLEMENTAR (não existe)

| ID | Recurso | Valor |
|---|---|---|
| I01 | Design glass completo (tokens, elevação, blur em camadas, ruído, motion) | identidade 2.0 |
| I02 | Histórico persistente 24 h (JSONL) + gráficos 1m/15m/1h/24h | deixa de ser “só agora” |
| I03 | Alertas e limites (temp CPU/GPU, RAM, disco, SMART) | uso profissional |
| I04 | Página/endpoint de diagnóstico de sensores | suporte sem adivinhação |
| I05 | GPU detalhada (VRAM, clock, potência) e ventoinhas extras do LHM | completude |
| I06 | Processos com ordenação CPU/RAM e busca | detalhes úteis |
| I07 | Latência de rede (gateway/DNS) e perda | monitoramento real |
| I08 | PIN/token opcional para o deck e confirmação de ações destrutivas | segurança |
| I09 | Manifest + ícones + modo tela cheia (instalável no Chrome 81) | acabamento de app |
| I10 | Ajustes de vidro/intensidade e densidade no Studio | personalização |
| I11 | Exportar/importar configuração e perfis | multi-PC |
| I12 | Log de eventos + “copiar relatório” | suporte |
| I13 | Testes de contrato (script) e smoke de tela | confiança para evoluir |

## 10. Riscos e dívida (prioridade)

| # | Risco | Sev. | Mitigação |
|---|---|---|---|
| R1 | `/api/action` sem autenticação em toda a LAN | Média | PIN/token (I08) + confirmação para `lock`/`monitoroff`/`shot` |
| R2 | Config corrompido derruba a UI | Média | schema + `.bak` + fallback para padrão |
| R3 | Falha silenciosa de sensor (CPUs novas, LHM) | Média | log + `/api/diag` + aviso no cartão |
| R4 | `backdrop-filter` em 6 cartões pode custar FPS no tablet | Média | medir frame time; vidro “fake” (gradiente+realce) onde doer |
| R5 | Amostra na thread de UI | Média | thread dedicada (M04) |
| R6 | GPU % somando instâncias | Baixa | normalização (M06) |
| R7 | Reflexão sobre LHM quebra em update da DLL | Média | fixar 0.9.6 + teste de fumaça no build |
| R8 | Sem `Content-Length`/gzip | Baixa | M05 |
| R9 | `TickCount` | Baixa | M07 |
| R10 | Sem testes automatizados | Média | I13 antes das mudanças visuais grandes |

## 11. Plano proposto para o 2.0 (sem reconstruir)

**Fase 1 — Fundação e rede de segurança (curta)**
1. Congelar contrato com teste de fumaça (I13): script PowerShell valida campos e telas.
2. Log + `/api/diag` + versão no exe/JSON (M03, M11, M12).
3. Config com validação e `.bak` (M02) + migration do `config.json` atual.

**Fase 2 — Glassmorphism (visual)**
1. Tokens (`--glass-*`, `--elev-*`, escala tipográfica 10/12/16/30 px, raio 18).
2. Camadas: fundo → aurora → vidro do cartão → conteúdo → realce; borda 1 px + realce interno + sombra profunda + ruído 3%.
3. Vidro nos gráficos (área com gradiente alpha) e nos chips; anel com brilho contido (sem halos).
4. Movimento: 180–260 ms só em transform/opacity; aurora mais lenta; sem animação em loop por cartão.
5. Medição no tablet: frame time com painel cheio; se `backdrop-filter` custar, trocar por vidro sintético por cartão.

**Fase 3 — Dados (profissional)**
1. Histórico 24 h em JSONL + gráficos com janelas (I02).
2. Alertas/limites com destaque no cartão e no topo (I03).
3. GPU detalhada + ventoinhas (I05); rede com latência (I07); processos ordenáveis (I06).

**Fase 4 — Operação**
1. PIN/token do deck (I08); ajustes de vidro no Studio (I10); export/import (I11).
2. Manifest/ícones (I09), documentação consolidada (M13), zip portátil e instalador opcional.

**Critérios de aceite da fase 2:** contrato `/api/live` inalterado; 5 telas idênticas em função; config atual carrega sem reset;
sem queda de FPS perceptível no tablet; contraste AA nos textos; tudo offline; portátil continua funcionando.

## 12. Rollback

```
git log --oneline            # d0aac8c baseline
git checkout baseline-auditoria -- .
```

Além disso: `Backups\SnoopView-backup-2026-12-06.zip` (16 MB, projeto + portátil + GUIA) e a pasta
`SnoopView-Portatil\` intacta. Nenhum arquivo de código foi alterado para produzir este relatório.