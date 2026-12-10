# Galaxy Tab 3 7.0 (SM-T211) — ROM leve + Snoop View + PhoneBox

> Guia preparado para o seu tablet. Leia a seção 1 antes de apagar qualquer coisa.

## 0. Snoop View — o painel do PC que abre no tablet (pronto)

Este é o app que substituiu o monitor antigo e o PhoneBox para o seu caso: um programa
pequeno que roda no PC (bandeja do Windows) e publica um painel em tempo real na rede local.
O tablet abre no Chrome e mostra **CPU, GPU, memória, rede, discos e processos** do PC,
além das **temperaturas e potências** da CPU e da GPU e da **temperatura de cada disco**.

| Item | Valor |
|---|---|
| Endereço no tablet | **http://192.168.1.240:8090** |
| No PC | atalho **Snoop View** na área de trabalho (ou ícone na bandeja) |
| Porta | 8090 (TCP, liberada no firewall do Windows) |
| Inicia com o Windows | sim (chave HKCU\...\Run\SnoopView) |
| Pasta | `Tab3-SM-T211\SnoopView` (exe + `www\index.html`); a versão portátil é `SnoopView-Portatil\` |
| Aparência | marca Snoop View, seis temas, editor visual com perfis completos, 7 telas + a tela de configurações |
| Temperaturas | **CPU, GPU e discos: o app lê sozinho** (CPU pelo driver PawnIO). Afterburner é opcional |

### Como usar no tablet
1. Tablet na horizontal, Wi-Fi no mesmo roteador do PC.
2. Abra o Chrome e digite `192.168.1.240:8090` (vale salvar como favorito).
3. **Toque uma vez na tela** para entrar em tela cheia (some a barra do Chrome).
4. Use as pílulas do topo: **painel**, **detalhes**, **sistema**, **estúdio**, **controles**, **diagnóstico** e **exportar**. A **engrenagem** à direita abre as configurações.

### O que tem em cada tela
- **painel** — no padrão, 6 cartões: processador (anel + 16 núcleos + GHz + **°C e watts**),
  memória (com a faixa de temperatura CPU/GPU), placa de vídeo (uso 3D + app que mais usa +
  **°C**), rede (↓/↑ + gráfico), armazenamento (anel + leitura/escrita) e os 5 processos que
  mais consomem CPU. No **estúdio** dá para ligar também **relógio**, **temperaturas**,
  **gráficos** e **alertas**.
- **armazenamento** tem dois modos, escolhidos no **estúdio**: um disco só (anel, em uso,
  livre, total, E/S e a temperatura dele) ou **todos** — uma linha por disco com letra,
  barra, % e °C. Pendrive e HD externo entram na lista sozinhos quando você conecta.
- **detalhes** — os 16 núcleos em grade com barras individuais (a temperatura da CPU aparece
  no canto do cartão), top 8 processos com CPU e memória, e um cartão só de rede + disco.
- **histórico local** — na barra da central técnica, dentro de detalhes, o botão “histórico
  local” abre o histórico persistente gravado a cada 30 s. Consulte 24 h, 7, 30, 90 dias ou
  um período personalizado, com médias, picos, temperaturas máximas, comparação com o
  período anterior e ocorrências de alertas. Ele é separado do histórico da sessão (memória).
- **sistema** — nome da máquina, Windows, tempo ligado, modelo do processador e da GPU com
  **temperatura, hot spot e potência**, memória total/em uso, disco e IP/MAC.
- **estúdio** — o editor visual: escolhe até 10 widgets, arrasta, redimensiona, ajusta
  colunas, espaçamento e encaixe, esconde indicadores, troca o tema e cria perfis de layout.
  Tem prévia em 1024×600 e salva no PC.
- **controles** — o tablet como teclado do PC: 9 botões grandes (volume, mudo, mídia,
  bloquear, apagar a tela e captura). Cada toque age no PC na hora.
- **diagnóstico** — a central de diagnóstico local. Ela cruza o histórico de 24 h, 7 ou 30
  dias com a leitura atual e mostra possíveis problemas de CPU, GPU, RAM, discos, rede e
  processos. Cada cartão traz o sensor, o valor encontrado, a condição que acionou, uma
  explicação possível, uma verificação sugerida e a severidade. Toque em **marcar analisado**
  para guardar que você já leu; o estado fica no navegador. Nada é reparado, encerrado ou
  alterado automaticamente — a central só informa.
- **exportar** — salva os dados do painel em arquivos no seu PC (CSV, JSON ou relatório
  HTML), com filtro de período e de categoria. Nada sai para a internet (detalhes abaixo).
- **configurações** — a engrenagem no canto direito do topo (não é uma pílula) abre os
  ajustes do app, com doze seções na coluna da esquerda: frequência de coleta, unidade de
  temperatura, unidade de velocidade, temas, alertas, histórico, iniciar com o Windows,
  bandeja do sistema, notificações, perfis, exportação e restaurar padrões. Cada mudança
  vale na hora e é gravada sozinha; o rodapé diz o que foi aplicado na última ação.

### Temperaturas (CPU, GPU e discos)
O Snoop View lê os sensores **sozinho** — não precisa do Afterburner nem de outro programa
aberto:

- **CPU** — temperatura e watts, com o **LibreHardwareMonitor 0.9.6** embutido e o driver
  **PawnIO** (instalado uma vez neste PC). É o driver assinado que o Windows aceita; sem ele
  a CPU fica em “—” e todo o resto continua funcionando.
- **Placa de vídeo** — temperatura, hot spot e potência, pela API da AMD.
- **Discos** — temperatura de cada disco (SMART), atualizada a cada 30 s para não ficar
  consultando o disco toda hora. CPU e GPU são lidas a cada 1 s.

| Sensor | Sem Afterburner | Com Afterburner |
|---|---|---|
| CPU — °C | 40–48 °C | igual (quem lê é o app) |
| CPU — watts | “—” | 35–50 W |
| GPU — °C e hot spot | 50–56 °C (hot spot ~3 °C acima) | igual |
| GPU — watts e ventoinha | “—” | 35 W · 0 rpm |
| Discos — C:, D:, E:, pendrive | 39 / 37 / 40 °C | igual |

Com o Afterburner aberto o app só **completa** o que falta (potência da CPU, potência e
ventoinha da GPU); as temperaturas vêm sempre do app, então os números são os mesmos com ou
sem ele. A temperatura da CPU é o **Tctl/Tdie** do Ryzen (a leitura real do processador).

- O cartão **Aparência** do estúdio mostra a linha **sensores:** com as fontes ativas
  (`lhm`, `lhm + afterburner`).
- O app deixa o driver no **início automático** (senão a CPU sumiria depois de reiniciar).
- O driver fica em `C:\Program Files\PawnIO` e pode ser removido por lá (`uninstall.exe`);
  sem ele o app continua igual, só a CPU fica em “—”. Ele é gratuito e de código aberto
  (GPL-2.0); o instalador vai junto na pasta `extras` da versão portátil.

### Se algo não abrir
- O ícone da bandeja mostra o endereço atual do PC (se o roteador trocar o IP, use o do menu).
- PC dormindo/desligado = painel mostra “sem conexão com o PC”.
- Firewall: menu da bandeja → **Acesso pelo tablet** mostra “liberado” ou “liberar…”.
  Nesta máquina a regra **Snoop View 8090** vale para Domínio e Particular (a Ethernet é
  “Particular”); se o Windows classificar a rede como “Pública”, o tablet fica bloqueado
  até você liberar de novo. O próprio menu cria e remove a regra (um único pedido de
  administrador). Não existe porta liberada por padrão: portas 80 e 443 também são
  filtradas para conexões de entrada.
- Não confunda liberação com endereço: o tablet precisa estar na mesma rede e o app
  escutando. Sem administrador ele atende em 127.0.0.1 e no IP da máquina.
- Temperatura da **CPU** em “—”: menu da bandeja → **Instalar driver de sensores (PawnIO)**
  e confirme o pedido de administrador (é o caso de uma cópia portátil em outro PC).
- Para reiniciar o app: feche pelo menu da bandeja (**Sair**) e abra o atalho de novo.

### Versão portátil (pasta + zip)
A pasta **SnoopView-Portatil** (e o `SnoopView-Portatil.zip`) é o app inteiro, sem instalador:
roda de qualquer pasta ou pendrive, não cria atalhos e não grava início automático no registro
(é o arquivo `portatil.flag` que liga esse modo).

- Copie a pasta, rode **SnoopView.exe** e use o menu da bandeja como sempre.
- No primeiro uso em outro PC, abra o menu da bandeja → **Acesso pelo tablet: liberar…**
  e confirme o pedido de administrador: o app cria a regra de entrada **TCP 8090** para
  redes Particulares. A porta não é liberada por padrão em nenhum Windows, e portas 80
  e 443 também são filtradas. Para bloquear depois, use **Remover liberação do tablet…**.
- Se aparecer “porta ocupada”, feche a outra cópia (menu → **Sair**).
- Sem permissão de administrador ele também abre: atende no IP da rede e em 127.0.0.1.
- Ele grava `www\config.json` (layout, tema, indicadores, perfis e discos escolhidos) e o histórico local em
  `history\` (amostras de 30 s, alertas e `settings.txt`), na pasta do app ou em
  `%LOCALAPPDATA%\SnoopView\history` se a pasta não for gravável. A retenção padrão é 7 dias.
  Em outro PC a pasta de exportação começa em `Documentos\SnoopView\Exportações`; use
  **exportar → escolher pasta** para gravar, por exemplo, direto no pendrive.
- Para a CPU aparecer em outro PC, use o menu **Instalar driver de sensores (PawnIO)** (o
  instalador vai na subpasta `extras`).

### Estúdio — montar o painel do seu jeito (arrastando)
Toque na pílula **estúdio** no topo. À esquerda fica um **mini painel** com a mesma grade
12 × 6 da tela grande; à direita ficam as abas **layout**, **aparência** e **perfis**. Você
monta com o dedo (ou com o mouse, no PC) e vê o resultado na hora. Para gravar, toque em
**salvar no PC**. A configuração fica em `SnoopView\www\config.json`, então o tablet (e
qualquer navegador da casa) abre já do jeito que você deixou.

O painel pode ter até **10 widgets**: processador, memória, placa de vídeo, rede,
armazenamento, processos, relógio, temperaturas, gráficos e alertas. Os quatro últimos
começam desligados; os seis primeiros são o painel de sempre.

| Gesto | O que faz |
|---|---|
| **tocar num chip de widget** | liga ou desliga o widget. O contador mostra quantos estão ativos (ex.: `6 de 10`). |
| **arrastar um bloco** | o bloco sai da grade e anda colado ao dedo, sem travar em célula e sem voltar para o lugar antigo. O lugar onde você soltou é o que fica — mesmo que ele fique por cima de outro bloco (o aviso avisa). |
| **puxar o canto** (quadradinho colorido) | redimensiona o widget seguindo o dedo. O mínimo é 2×2 e o máximo é a borda da grade. Se o tamanho pedido não couber, o bloco encolhe até caber em vez de ficar parado. O canto é maior para o dedo. |
| **setas do teclado** (no PC) ou **← ↑ ↓ →** no painel | movem o bloco selecionado de célula em célula, para ajuste fino. |
| **tocar num bloco** | seleciona e abre as ferramentas: nome, posição, tamanho, `−`/`+` de largura e altura, **← ↑ ↓ →** e **ocultar**. |

O mini painel usa a mesma grade do painel de verdade: **12 colunas por 6 linhas**. O selo ao
lado de **Estúdio** mostra quantas células estão livres — `grade cheia` quando as 72 estão
ocupadas. Nesse caso, toque no bloco e use `−` (ou **ocultar** um widget) para abrir espaço;
blocos do mesmo tamanho ainda podem trocar de lugar. Cartão baixinho (2 linhas) entra no modo
compacto, com anel menor, para o conteúdo não cortar.

| Controles de layout | O que faz |
|---|---|
| **Colunas 3 / 2** | dois modelos prontos de layout. O 2 empilha em duas colunas de cartões mais baixos; mexer no modelo reorganiza o que já estava montado. |
| **Encaixe 1 / 2** | o passo do arraste e do redimensionamento: livre (1 célula) ou em pares (2 células). |
| **Espaçamento** | de 0 a 16 px entre os cartões do painel. |
| **Mostrar grade** | liga/desliga só as linhas de referência do editor; não aparecem no painel final. |
| **Encaixar tudo** | procura posições livres para todos os widgets ligados, dos maiores para os menores. Se algum não couber, não mexe em nada e avisa. |
| **Ocultar** | tira o widget selecionado do painel. Ele volta ao tocar no chip correspondente. |

| Aparência e perfis | O que faz |
|---|---|
| **Tema** | Neon, Ice Blue, Purple Night, Inferno, Stealth ou Personalizado. O modo escuro/claro, o papel de parede, o brilho, a transparência, o desfoque e o raio também ficam nesta aba. |
| **Cores** | no tema Personalizado, escolha primária, secundária e a cor dos gráficos. |
| **Indicadores** | com um bloco selecionado, ligue/desligue anel, núcleos, temperatura, gráfico, taxas, E/S, rodapé, segundos, data ou lista de alertas. |
| **Discos no painel** | uma pílula por disco (com a temperatura dele) e a pílula **todos**: `C:` mostra só o sistema, `D:`/`E:`/pendrive mostra o escolhido, **todos** mostra a lista com todos os discos e a % de cada um. |
| **Extras do painel** | **gráficos e barras** (histórico), **temperaturas** (as faixas de °C) e **relógio do topo** continuam valendo para o painel inteiro. |
| **Perfis** | até 12 perfis completos. Cada um guarda layout, widgets, sensores, tema, cores, preferências visuais, pontos dos gráficos e intervalo de atualização. Crie, renomeie, duplique, exclua, exporte e importe. O perfil **Padrão** não pode ser renomeado nem excluído. O botão da prévia também leva você ao perfil ativo. |
| **Prévia** | abre o painel em 1024×600, com os gráficos redesenhados, sem sair do editor. Fecha em **fechar**, no fundo ou com `Esc`. |
| **salvar no PC** | grava a configuração (a etiqueta muda de “não salvo” para “salvo”). Nada é gravado sozinho. |
| **padrão** | volta o layout de fábrica (3 colunas, seis cartões, espaçamento 9) e mantém tema, indicadores e os demais perfis. Pede confirmação. |

Se apagar o `config.json`, o painel volta ao padrão. O estúdio não muda o que o app mede,
só o que aparece na tela. A escolha dos discos também fica gravada ali (chave `diskSel`):
`"*"` = todos, `"C:"`/`"D:"` = aquele disco, vazio = o disco do sistema.

Se o navegador tiver barra de endereço (a área útil fica 1024×552, por exemplo), o painel se
ajusta por zoom do próprio navegador, não por uma imagem reduzida: o texto continua nítido.
Os cartões ficaram com fundo um pouco mais sólido e os rótulos com mais contraste para ler
de longe, sem perder o tema de vidro.

### Perfis prontos (completo, gaming, minimalista…)
Na primeira vez o app já traz cinco perfis prontos, além do **Padrão** (que guarda a tela
como você deixou):

| Perfil | Para quê |
|---|---|
| **Completo** | tudo ligado: processador, memória, placa de vídeo, rede, armazenamento, processos, relógio, temperaturas, gráficos e alertas. |
| **Gaming** | CPU, GPU, memória e temperaturas em primeiro plano, com gráficos e pontos de histórico mais longos para ver o que aconteceu durante a partida. |
| **Minimalista** | só processador, memória, rede e relógio — limpo e legível de longe, sem brilho nem desfoque. |
| **Monitoramento térmico** | temperaturas, gráficos e discos, com o histórico dos sensores em destaque. |
| **Diagnóstico** | processos, alertas, gráficos e rede, junto da central de diagnóstico. |

| Botão | O que faz |
|---|---|
| **lista de perfis** | aplica o perfil escolhido na hora, com o tema, as cores e os widgets dele. A troca só vale depois de **salvar no PC**. |
| **nome do novo perfil → criar** | cria um perfil vazio a partir do que está na tela agora (até 12). |
| **novo nome do perfil → renomear** | renomeia o perfil ativo. Esse botão fica desligado no **Padrão**. |
| **duplicar atual** | copia o perfil ativo inteiro, com um nome novo automático (`Gaming 2`, `Gaming 3`…). |
| **excluir** | apaga o perfil ativo e volta para o **Padrão**. Pede confirmação. |
| **exportar atual** / **exportar todos** | baixa um arquivo `.json` com os perfis escolhidos (o Chrome salva em Downloads). |
| **importar** | escolhe um arquivo `.json`, **mostra o que foi validado** e só aplica depois de tocar em **importar** de novo. |

O que você apagar não volta: os perfis prontos entram **uma única vez**, na primeira
execução (chave `seeded` do `config.json`). Se apagar o **Gaming**, ele não reaparece.

Importar é seguro e não aplica nada sozinho: o app lê o JSON, confere formato, nome, layout,
cardápio de widgets, tema, cores e gráficos, e monta o perfil de novo campo por campo.
**Nenhum código do arquivo é executado** e um arquivo inválido só mostra o motivo na tela.
Perfis importados ganham um nome com ` (2)`, ` (3)` quando o nome já existe e não substituem
nada. O arquivo é limitado a 256 KB.

Depois de salvar, recarregue a página no tablet para ver o layout novo. O app em si não
precisa ser reiniciado.

### Controles — o tablet vira um painel de botões
Toque em **controles** e o tablet passa a agir no PC: cada botão manda um comando para o
app (o mesmo servidor do painel) e ele executa no Windows. Funciona do PC e do tablet.

| Botão | O que faz no PC |
|---|---|
| **volume −** / **volume +** | baixa e sobe o volume do sistema (as mesmas teclas do teclado) |
| **mudo** | liga/desliga o som |
| **anterior** / **play-pausa** / **próxima** | controla o que estiver tocando (Spotify, YouTube, player) |
| **bloquear pc** | trava a sessão (volta com a senha) |
| **tela apagada** | apaga o monitor sem suspender o PC; mexa no mouse para voltar |
| **captura** | salva um PNG da tela em `Imagens\Snoop View\` |

O botão pisca em verde quando o comando foi aceito e em vermelho quando falhou. A lista é
**fechada**: o app só aceita esses comandos, nunca um comando livre vindo da rede — assim
ninguém na rede local consegue executar programa no seu PC pelo painel.

### Exportar — levar os dados para fora do painel
Toque em **exportar** (última pílula do topo). A tela tem três decisões só: o **formato**, o
**período** e as **categorias**. Embaixo do botão **gerar arquivo** aparece o resultado, e os
arquivos ficam gravados na pasta escolhida, dentro do seu computador.

| Formato | O que sai |
|---|---|
| **CSV** | um arquivo por categoria, com cabeçalho em português, separador vírgula e ponto decimal (abre em planilha) |
| **JSON** | um arquivo só, com tudo o que foi marcado (útil para quem for programar em cima) |
| **HTML** | um relatório pronto para abrir no navegador, com cartões de resumo, tabela de sensores, hardware, alertas e processos |

**Períodos:** 24 h, 7 dias, 30 dias, tudo ou **período** (você digita a data de início e de
fim). Os botões que pedem mais tempo do que o histórico guardado ficam desligados.
**Categorias:** sensores, hardware, alertas, diagnósticos, processos e desempenho — toque
para ligar e desligar; o botão mostra quantas estão marcadas.

| Categoria | Vale para o formato CSV |
|---|---|
| sensores | histórico de 30 s: CPU, memória, GPU, rede, discos e temperaturas |
| hardware | inventário: CPU (núcleos, threads, modelos), pentes de memória, GPU com VRAM, discos e rede |
| alertas | ocorrências da central de alertas (regra, sensor, limite, pico, estado) |
| diagnósticos | os achados da central de diagnóstico, com severidade e verificação sugerida |
| processos | lista de processos do momento (CPU, memória, sessão, tempo de vida) |
| desempenho | mínimo, média e máximo de cada série no período, com a hora do pico |

- **Onde salvar:** o caminho aparece no topo da tela. **escolher pasta** abre a janela do
  Windows (ou, no tablet, pede a escolha no PC); **abrir pasta** abre a pasta no Explorador.
  A pasta padrão é `Documentos\SnoopView\Exportações`. A escolha fica guardada em
  `history\export.txt`.
- **Nada é sobrescrito:** se o arquivo já existir, o novo recebe `-2`, `-3`… no nome.
- **Nada sai para a internet:** o arquivo é montado e gravado pelo próprio app, na pasta do
  PC. O app só atende endereços da rede local (o tablet, o próprio PC) e nunca faz chamada
  para fora. Se quiser mandar o arquivo para alguém, é você quem decide e envia.
- **Privacidade do que sai:** o CSV e o JSON de processos levam o nome dos programas abertos;
  o JSON e o HTML levam o nome da máquina e o modelo do processador. Para um relatório mais
  curto, desligue **processos** antes de gerar.
- O arquivo é gerado na hora: os números são os do histórico guardado (amostras de 30 s) e os
  da leitura no momento do toque (hardware, processos e alertas).

### Offline, integridade e sensores (Etapa 12)
O Snoop View não precisa de internet para funcionar: o painel, as imagens e todo o código são
servidos pelo próprio PC. Não há login, conta, CDN, telemetria nem envio de dados para fora —
o tablet só conversa com o endereço do PC na rede local.

Para conferir isso a qualquer momento, toque no rótulo **sensores** no canto do cartão
**Temperaturas** (ou abra a engrenagem e escolha **Offline**). A tela mostra:

- **Internet / CDN:** quantos links externos existem no HTML (o esperado é **0**) e se a
  política de segurança do navegador está ativa.
- **Configuração e histórico:** se `www\config.json` está válido, quantas linhas do histórico
  foram conferidas, se a gravação atômica está funcionando e quantas recuperações já ocorreram.
- **Sensores:** quantos estão com leitura real, estimada, desatualizada ou indisponível. Cada
  leitura carrega identificador, categoria, nome, valor, unidade, fonte, horário, estado e
  dispositivo; a lista mostra o que não está normal agora.
- **Arquivos locais:** SHA-256 curto e estado de cada arquivo (config, preferências, histórico e
  pasta de exportação). O botão **verificar agora** refaz a conferência.

Os estados são explícitos e nunca se confundem:

| Estado | Significado |
|---|---|
| `ok` | leitura real e recente |
| `≈ estimado` | valor calculado (por exemplo, clock pela média dos núcleos), não é leitura direta |
| `há N s` | o sensor parou de responder; o último valor conhecido continua visível com a idade |
| `sem sensor` | o hardware não oferece a leitura ou ela não respondeu; o valor fica vazio, nunca `0` |

Zero real continua zero. Se uma DLL de sensor for apagada, o app abre normalmente e apenas as
leituras afetadas aparecem como indisponíveis; o restante do painel continua atualizando. As
preferências e o histórico ficam no PC e continuam lá depois de reiniciar. Para recuperar um
`config.json` danificado, o app guarda a cópia em `history\recuperados\` e restaura o último
backup válido sozinho.

### Leve o dia inteiro (Etapa 13)
O Snoop View pode ficar aberto semanas: a coleta de sensores roda em segundo plano, em uma
thread própria, e a tela só pega o último quadro pronto. Na prática:

- O tablet continua respondendo mesmo quando uma leitura demora — a interface não espera o
  sensor terminar.
- Se uma leitura falhar (um disco sem resposta, um driver ausente), só aquela área fica
  indisponível; o resto do painel continua atualizando.
- O histórico em memória é um buffer circular de 24 h, então a memória não cresce com o tempo.
- Nada é redesenhado à toa: só o cartão que mudou é reescrito, gráficos escondidos não são
  redesenhados e a aba em segundo plano atualiza mais devagar.
- Quem quiser conferir os números pode abrir `/api/perf` no navegador do PC: mostra tempo de
  cada amostra, falhas por área, pontos do histórico, atraso da interface, memória, threads e
  handles. É só leitura e não muda nada no painel.

Ao sair pelo ícone da bandeja, a coleta é encerrada e o app fecha de imediato.

### Som dos alertas (Etapa 16)
Aviso na tela sem som passa batido de longe. A engrenagem → **Alertas** agora tem a seção
**Som dos alertas**, com dez sons levados dentro do app (`www\sons`): Mensagem, Bolha, Sino,
Três notas, Whoosh, Lembrete, Tique-taque, Chicote, Campainha e Bateria fraca.

| O que ajustar | Onde | O que faz |
| --- | --- | --- |
| Som nos alertas | engrenagem → alertas | liga ou desliga o áudio; os avisos na tela continuam |
| Som do aviso | engrenagem → alertas | som para regras de **atenção** |
| Som crítico | engrenagem → alertas | som para regras **críticas** |
| Volume | engrenagem → alertas | 0 a 100%, só dos alertas, independente do volume do tablet |
| testar aviso / testar crítico | engrenagem → alertas | toca na hora, no tablet, e o rodapé confirma |

O som segue o aviso na tela: se os avisos estão desligados, se o mesmo texto está no intervalo
de repetição ou se a prioridade é menor que a mínima, nada toca — e a central de alertas
continua registrando tudo igual. O botão “mostrar um aviso de teste” das notificações também
toca o som, e “restaurar padrões” devolve Mensagem, Campainha e 55%.

No Chrome do tablet, o áudio só é liberado depois de um toque na tela (política de reprodução
automática). O primeiro **testar** já libera; depois disso os alertas tocam sozinhos. Se você
recarregar a página, toque uma vez de novo. A escolha e o volume ficam no navegador do tablet
(`sv.sounds.v1`), junto com as regras dos alertas.

Os dez áudios são WAV locais com licença **CC0 1.0** (domínio público), do acervo
[Larpea — notification sound effects](https://larpea.com/tools/notification-sound-effects).
Nenhum som original do Windows, do Android ou de celular é usado, e o painel continua sem
buscar nada na internet: o servidor local entrega os arquivos de `www\sons`.
### Ajustes não saem mais da tela (Etapa 17)
Ao editar o visual no **Estúdio**, às vezes a tela toda saía do lugar: a página de ajustes é
mais alta que o painel fixo de 1024×600 e, ao arrastar o dedo na lista, o tablet rolava a
página inteira em vez de só a lista. O painel sumia da vista e parecia erro.

Agora a lista de ajustes não repassa o arrasto para a página, e se algo rolar por fora a
posição volta sozinha. Se acontecer de novo, toque na engrenagem e aperte F5 — nenhum ajuste
salvo é perdido.

### Idiomas, texto maior e ícone por cartão (Etapa 18)
O nome **Studio** agora é **Estúdio**, e a tela de configurações virou uma central grande,
com as seções à esquerda e cartões pequenos à direita. A primeira seção, **Opções**, mostra 23
cartões; cada um tem um liga-desliga e o botão **abrir**. Desligado, o ajuste sai da lista e a
sua escolha fica guardada; ligado, ele volta como estava.

- **Idiomas** — português, inglês e espanhol, na seção Idiomas ou na aba aparência do Estúdio.
  A troca é imediata e vale para as abas do topo, nomes dos cartões, títulos das seções, cartões
  da central e botões do Estúdio. Os textos longos de ajuda continuam em português.
- **Texto** — os botões **−** e **+** no cabeçalho mudam o tamanho de 88% a 124%, e o número
  entre eles mostra o valor. A seção Texto tem os atalhos 88%, 100%, 112% e 124%. O tamanho
  vale para o painel inteiro, inclusive a tela de configurações e o Estúdio, e fica salvo no
  `config.json` (por perfil).
- **Ícone de cada cartão** — 18 desenhos, além de “sem ícone”. Toque no cartão que quer mudar
  (na seção Ícones ou na aba aparência do Estúdio) e depois no desenho. “todos os cartões”
  aplica o mesmo em todos. O ícone aparece à esquerda do nome, com 21 px, e cresce junto com o
  texto; o termômetro das temperaturas também ficou maior.

Se algo parecer grande demais, volte para 100%: nada é cortado em nenhum dos passos, de 88% a
124% (medido nos dez cartões, em português, inglês e espanhol).

### Abas com ícone, cards que se movem e temperatura maior (Etapa 19)
As sete abas do topo agora ficam numa faixa de pílulas logo abaixo do nome do painel: cada
uma com o seu desenho e o rótulo, e a que está aberta preenchida em azul. O relógio e o selo
“ao vivo · 8h 35m” continuam na primeira linha, à direita, e o título não é mais coberto.

- **Temperaturas** — o número em °C ficou maior (19 px no lugar de 15) e vive numa pílula com
  o termômetro, a unidade e os watts. Ele cresce junto com o texto: 88%, 100% ou 124%.
  No cartão estreito da placa de vídeo a pílula é compacta, para não cortar nem em 124%.
- **Seta do cartão** — o “v” que abria os indicadores virou uma seta desenhada; quando o
  cartão abre, ela gira para cima.
- **Mover e redimensionar no Estúdio** — arraste um card; se ele cair em cima de outro, os
  dois trocam de lugar mantendo o tamanho de cada um. Se a área que sobrou não servir, o
  outro card vai para o primeiro vão livre do mesmo tamanho. Se nada couber, o card volta e
  aparece o aviso (o layout não se perde). Puxe o canto para redimensionar.
- **Ícones dos cartões** — na grade, cada desenho aparece sozinho, com o nome embaixo, sem a
  barra atrás; o escolhido ganha contorno ciano. São os mesmos 18 desenhos e o “sem ícone”.
- **Rolagem dos ajustes** — a tela de configurações voltou a rolar com o dedo. O que fica
  preso é só a página por fora; as listas internas (ajustes, seções, alertas e Estúdio) rolam
  de verdade.

Se algo parecer grande demais, volte para 100% nos botões − e +: de 88% a 124% nada é
cortado (medido nos dez cartões, nas três pontas).
### Tempo do PC, botão de doação e servidor reiniciável (Etapa 20)

- **O tempo do PC saiu do “ao vivo”** e virou um balão próprio, à esquerda dele, com a hora
  na frente: bolinha vermelha, `pc ligado`, o chip com o tempo (`1h 39m`) e `desde 13:59`.
  O “ao vivo” ficou só com a bolinha, o nome e o contador de alertas.
- O valor vem do `uptime` do `/api/live`, que é o tempo do **PC ligado** — não o tempo em
  que o app está aberto. Reiniciar o Snoop View não zera o número.
- **Doação**: entre os dois balões há um botão amarelo que abre um cartão com a mesma cara dos
  cartões do painel (título, texto e linhas de ação). Fecha com outro toque no botão, com
  Escape ou com um toque fora. A chave Pix e o link ficam em `DONATE`, no começo do bloco de
  interface do `index.html`; enquanto estiverem vazios, o cartão mostra “fale com quem te
  passou o snoop view”. Com a chave preenchida aparece **copiar chave**; com o link,
  **abrir página**.
- **“tablet” virou “dispositivo”** no menu da bandeja e nos textos do painel, porque o app
  agora vai para outras telas. A descrição da regra de firewall também mudou (é o texto que
  aparece no Windows). Os caminhos e o funcionamento são os mesmos.
- No menu da bandeja, logo abaixo de **Remover liberação do dispositivo…**, entrou
  **Reiniciar servidor (porta ocupada)…**: ele fecha a escuta da 8090 e abre de novo, avisa o
  resultado e, se a porta continuar presa, mostra o erro e oferece listar os processos que
  estão nela (`netstat -ano`). Serve para quando outro programa pegou a porta ou quando a
  escuta morreu sozinha — o app não precisa ser fechado.
- Se a porta já estiver presa quando o app abre, agora aparece um aviso na bandeja em vez de
  o painel ficar mudo.

### O cartão de doação (Etapa 21)

- O botão amarelo do cabeçalho agora abre o **cartão de doação**: título, texto curto, o QR do
  Pix à esquerda, o botão roxo **doar agora**, o botão dourado **copiar código pix**, a linha
  `chave: xsnoopx@msn.com · qualquer valor · obrigado!` e o botão **falar no discord**.
- O cartão abre **centralizado logo abaixo do cabeçalho** e flutua por cima do painel: abrir e
  fechar não mexe no tamanho dos cartões nem empurra a grade. Fecha com outro toque no botão,
  com Escape ou com um toque fora.
- **O QR é desenhado pelo próprio painel**, a partir de uma matriz pronta embutida no
  `index.html`. Não há gerador em tempo de execução, não há internet e não há serviço de
  terceiros: o mesmo desenho aparece no PC, no tablet e no celular.
- Tudo que muda fica em `DONATE`, no começo do bloco de doação:
  `pix` (a chave, que também é o texto do QR), `url` (link do “doar agora”; vazio copia a
  chave), `discord` (convite; vazio esconde o botão) e `brcode` (copia-e-cola, opcional).
  Se trocar a chave, o QR deixa de ser desenhado até a matriz ser trocada junto — o cartão
  avisa mostrando a chave nova e o QR antigo não aparece.
- Os textos do cartão entram no mesmo dicionário do resto do painel: português, inglês e
  espanhol.

### Descanso com uso, temperatura e memória livre (Etapa 33 / 3.4.8)

A tela de descanso mostrava só um número por peça — e o da GPU era a temperatura, o que deixava a
tela sem dizer o que realmente importa quando o PC está trabalhando sozinho. Agora ela fica assim:

| coluna | anel | embaixo do anel |
| --- | --- | --- |
| processador | uso em % | temperatura (âmbar, vermelha acima de 80 °C) |
| vídeo | uso em % | temperatura (âmbar, vermelha acima de 80 °C) |
| memória | uso em % | quanto está livre ("15,6 GB livre") |

- o anel acompanha o uso em tempo real; uso muito baixo continua com o número visível, só mais discreto;
- a temperatura respeita a unidade escolhida em Configurações (°C ou °F);
- peça sem sensor aparece como **—**, nunca com um número inventado;
- os rótulos mudam de idioma com o painel (processador / processor / procesador);
- um toque na tela continua voltando ao painel, e nada disso interfere no modo descanso por tempo.

### Importar perfis quando não há vaga (Etapa 32 / 3.4.7)

Importar um arquivo de perfis podia terminar em "arquivo recusado: o arquivo tem 7 perfis e só há
6 espaços" — mesmo quando o arquivo apenas repetia perfis que já existiam (que entram por cima, sem
ocupar vaga nova). A conta contava o mesmo nome duas vezes. Agora:

- o arquivo é conferido de verdade: perfil de nome repetido **troca** o que já existe, perfil novo
  ocupa vaga livre e, sem vaga livre, os perfis **mais antigos da lista** cedem o lugar;
- a caixa mostra quem sai antes de você confirmar, e o botão diz exatamente o que vai fazer
  ("importar 7 · tirar 5 · trocar 1");
- depois de importar, o mesmo botão vira **desfazer importação** e devolve a lista exatamente como
  estava, **inclusive a ordem** — nada é apagado de vez enquanto você não salvar;
- a aba Perfis mostra **"6 de 12"** no canto: quantos perfis existem e quantos cabem;
- o aviso "arquivo recusado" só aparece quando o arquivo é inválido (JSON quebrado, perfil sem
  widget, posição fora da grade, mais de 12 perfis de uma vez).

### Descanso com tempo escolhido (Etapa 31 / 3.4.6)

O painel entrava na tela de descanso sozinho depois de 15 minutos sem toque — e não havia jeito
de mudar isso: era um número fixo no código. Quem só queria olhar o painel de vez em quando
achava que o app "cai" sozinho no descanso.

Agora existe a seção **Descanso** na central de configurações (engrenagem → Descanso):

- **Descanso automático** com um liga-desliga: desligado, a tela nunca entra no descanso; o
  botão da lua continua entrando quando você quiser.
- **Tempo pronto:** 1 min, 5 min, 15 min, 30 min ou 1 hora, aplicado no toque.
- **Tempo personalizado:** minutos e segundos (de 15 segundos a 24 horas), com o botão
  *aplicar tempo personalizado*.
- **DESLIGADO** num botão só, e **testar a tela de descanso** para ver como fica.
- A escolha fica salva no `config.json` do PC (campo `rest`, em segundos; `0` = desligado),
  vale na hora, sem recarregar, e **cada perfil pode ter a sua** — trocar de perfil não liga
  de volta o que você desligou.
- A central de opções ganhou o cartão **descanso** mostrando o tempo atual.

### Estúdio que responde no dedo (Etapa 30 / 3.4.5)

Se depois de trocar de perfil o Estúdio ficava parado — o bloco não saía do lugar, nada
acontecia — é porque o motor antigo prendia o gesto aos blocos desenhados naquele momento,
e a troca de perfil redesenhava a grade sem religar o toque. O motor foi refeito:

- **Um listener só no canvas.** Qualquer bloco desenhado depois (troca de perfil, aplicar,
  desfazer) já nasce arrastável, sem precisar recarregar a página.
- **Arraste com fantasma:** o bloco fica e um retângulo tracejado mostra onde ele vai cair.
- **Soltar em cima de outro bloco:** troca de lugar na hora, mesmo com tamanhos diferentes.
  Se o alvo cobre dois blocos, o que estava por baixo é remanejado para o espaço que sobrou.
  Se não houver vaga, o bloco desce de tamanho só o suficiente para caber e o aviso diz
  “bloco menor para caber”. Só quando nem 2 × 2 cabe o aviso é “a grade está cheia”.
- **Redimensionar pelo canto:** o bloco cresce e o vizinho encostado cede uma faixa (nunca
  fica menor que 2 × 2). Quando não cabe, o aviso explica em vez de não fazer nada.
- **Botões de ajuste fino** (+/–) do painel de ferramentas usam a mesma conta e voltaram a
  funcionar.

Vale para toque e para mouse, sem hover e sem duplo toque.

### Trocar de perfil e continuar arrastando (Etapa 28 / 3.4.3)

Cada perfil guarda também o tamanho dos blocos (o `Completo`, por exemplo, usa 3×3 e 2×3).
Antes, arrastar um bloco em cima de outro de tamanho diferente era recusado e o painel parecia
travado depois de trocar de perfil. Agora os dois trocam de retângulo inteiro, inclusive de
tamanho, e o aviso diz “(tamanhos trocados)”. Para desfazer, arraste de volta.
### Gesto fino e troca de lugar (Etapa 27 / 3.4.2)

A etapa 26 fez o toque chegar; faltava o Estúdio aceitar o gesto. Agora:

- O bloco anda de **uma célula por vez**, acompanhando o dedo (antes eram duas).
- Soltar um bloco em cima de outro **do mesmo tamanho** troca os dois de lugar na hora.
- Se o vizinho não couber na vaga que sobrou, ele é empurrado no sentido do gesto; sem
  espaço, a dica aparece e nada muda.
- A grade nunca termina com dois blocos empilhados — era isso que deixava o editor
  travado depois de uma solta infeliz.
- A versão aparece no fim da linha de dica do Estúdio.
### O gesto do dedo no Estúdio (Etapa 26 / 3.4.1)

No tablet, o arraste morria no primeiro instante: o Chrome manda `pointerdown` e depois
`touchstart`, e o toque que impedia a página de rolar fazia o navegador cancelar a
sequência do ponteiro (`pointercancel`) — que estava amarrada ao fim do arraste. O bloco
não seguia o dedo e só dava para mexer ocultando e ligando o widget de novo.

- O dedo agora começa e termina o gesto pelos **eventos de toque**; o
  `pointercancel` não derruba mais o arraste.
- Se o navegador só mandar eventos de ponteiro, o gesto continua andando do mesmo jeito.
- O mouse não mudou.
### Estúdio que edita com a grade cheia (Etapa 25 / 3.4.0)

O layout padrão ocupa as 72 células (12 × 6). O Estúdio, porém, só mexia quando havia
espaço livre: o bloco crescia durante o gesto e voltava ao tamanho antigo, e o bloco
arrastado ficava **por cima** do vizinho — que sumia da vista e deixava o toque pegar o
de cima. Daí a sensação de que clicar num bloco matava o editor.

- **Arrastar para cima de outro bloco troca os dois de lugar.** O vizinho assume a vaga
  que ficou livre; se o tamanho não servir, ele procura a célula livre mais próxima. Sem
  vaga nenhuma, o gesto volta inteiro e nada fica sobreposto.
- **Crescer rouba a faixa do vizinho** encostado na borda que cresceu (ele nunca fica
  menor que 2 × 2). Vale para o puxador do canto, para o **+** de largura/altura e para
  as setas do **MOVER**.
- **O aviso diz o que aconteceu**: "trocou de lugar com placa de vídeo", "tamanho
  alterado" ou "não há espaço para isso agora".
- **No toque**, o gesto não rola mais a página junto com o dedo.
### Porta liberada sem administrador (Etapa 24 / 3.3.3)

O painel escuta pelo HTTP.sys, e o HTTP.sys só entrega a porta 8090 para quem tem
permissão de administrador. Quem iniciava o app pelo "Iniciar com o Windows" (chave
`Run`, sem UAC) via o aviso **"A porta 8090 continua sem abrir — Acesso negado"** e o
painel não atendia em lugar nenhum, mesmo com a porta vazia. O aviso ainda culpava outro
programa, o que mandava a investigação para o lado errado.

- **`PortAccess`** guarda a reserva de URL da porta (`netsh http add urlacl url=http://+:8090/`).
  Ela é criada uma única vez, com um UAC, e vale para todos os arranques seguintes — inclusive
  sem administrador.
- **No arranque**, se a escuta falhar com erro 5 (`ERROR_ACCESS_DENIED`) ou 10013 e a reserva
  não existir, o app pede a reserva, reabre a porta e continua. Se você cancelar o UAC, ele
  segue como antes e tenta de novo no próximo "Reiniciar servidor".
- **Na bandeja**, "Reiniciar servidor" distingue permissão negada de porta ocupada: no caso de
  permissão ele oferece criar a reserva, em vez de abrir a lista de processos.
- **"Acesso pelo dispositivo: liberar"** (firewall) agora cria a reserva da porta no mesmo
  pedido de administrador.
### Estúdio livre e fluido (Etapa 23 / 3.3.2)
O Estúdio deixou de “travar” no bloco que você pega. O gesto agora é livre:

- **Arrastar**: o bloco sai da grade e vira uma camada solta que anda colada ao dedo, pixel a
  pixel. Ele não pulava mais de célula em célula nem voltava para o lugar antigo ao soltar — o
  lugar onde você soltou é o que fica, mesmo que ele fique por cima de outro bloco (a barra
  avisa: “encaixado por cima do vizinho”). Se o gesto não sair do lugar, nada muda e a barra
  diz “não mudou de lugar”.
- **Redimensionar** pelo canto: o canto superior esquerdo fica preso e o puxador segue o dedo.
  Se o tamanho pedido não couber na área livre, o bloco encolhe coluna a coluna até caber,
  em vez de ficar parado. Mínimo 2×2, máximo a borda da grade.
- **Por dentro**: a posição e o tamanho agora vêm da grade (`colunas × cw`, `linhas × ch`) e
  não do retângulo que o navegador pinta, que arredonda 1–2 px e fazia a conta desandar.
  A grade só é gravada quando você solta.

### Correções da Etapa 22 (3.3.1)

- **Salvar as opções**: o painel mostrava “não foi possível salvar” em toda mudança, mesmo
  quando a configuração era gravada. Agora ele só mostra esse aviso se a gravação falhar de
  verdade; quando dá certo, o rodapé mostra “salvo no PC”.
- **Estúdio**: o bloco agora segue o dedo pelo **centro** e, ao soltar em cima de outro bloco,
  troca de lugar com ele — inclusive quando a grade está cheia. A troca escolhe o bloco mais
  próximo do centro. Se o toque se perder (dedo sai da tela), o editor se destrava sozinho em
  15 s; quando não há espaço, a barra do Estúdio avisa “posição ocupada” e explica como abrir
  espaço.
- **Central de alertas → Regras**: as 12 regras voltaram a aparecer com os controles de
  limite (+/−), severidade, histerese, tempo de espera, repetição, liga/desliga e silenciar.
  O limite continua em °C ou °F conforme a preferência de temperatura.

Nada mudou no contrato de `/api/live` e `/api/history`; o `config.json` do usuário não é
alterado pela atualização.
### Onde fica tudo (caminhos)

| O quê | Caminho |
| --- | --- |
| Aplicativo (é este arquivo que você abre) | `C:\Users\xsnoo\OneDrive\Área de Trabalho\Tab3-SM-T211\SnoopView\SnoopView.exe` |
| Página do painel (o visual) | `...\SnoopView\www\index.html` |
| Ajustes salvos pelo Estúdio | `...\SnoopView\www\config.json` |
| Log do aplicativo | `...\SnoopView\history\eventos.log` |
| Versão portátil (pasta) | `...\Tab3-SM-T211\SnoopView-Portatil\` |
| Versão portátil (ZIP) | `...\Tab3-SM-T211\SnoopView-Portatil.zip` |
| Cópias antigas | `...\Tab3-SM-T211\Backups\` |
| Endereço no tablet | `http://192.168.1.240:8090/` |

### Editar o visual
O layout é um HTML só: `SnoopView\www\index.html`. Salve o arquivo e aperte F5 no
navegador — não precisa recompilar. O executável só muda se você editar `App.cs`
(aí recompile com o `csc.exe` do .NET 4).

Na pasta do app ficam também o `LibreHardwareMonitorLib.dll` 0.9.6 e as DLLs que ele usa
(leitura de CPU, GPU e discos), além do `LibreHardwareMonitor-NOTICE.txt` (licença MPL-2.0).
Elas precisam ficar **junto do `SnoopView.exe`**: se forem apagadas, o app continua abrindo,
mas sem as temperaturas.

---

## 1. O limite desse aparelho (importante)

| Item | Situação |
|---|---|
| Modelo | SM-T211 (Galaxy Tab 3 7.0 3G), codename **lt023g** |
| Hardware | Marvell PXA986 dual-core 1.2 GHz, 1 GB RAM, 8 GB, 1024x600 |
| Android máximo oficial | **4.4.2 KitKat (API 19)** |
| SIM Dashboard | roda (versão antiga do app; a atual pede Android 5+) |
| PhoneBox (app Android) | exige **Android 5.0+ (API 21)** — não instala em 4.4.2 |
| Única ROM 5+ para lt023g | LineageOS 14.1 não oficial (2017) — tópico no XDA marcado **ABANDONED / NOT BOOTING** |

Resumo: **não existe ROM que faça o PhoneBox rodar nesse tablet.** A LineageOS 14.1 para
lt023g nunca inicializou (o driver de GPU Galcore não sobe) e o projeto foi abandonado em 2017.
O que dá para fazer com segurança é deixá-lo bem mais leve no 4.4.2 e continuar usando o
SIM Dashboard. Para o PhoneBox, o caminho prático é um segundo aparelho Android 6+.

O painel do PhoneBox **não abre no navegador** do tablet: o agente só serve `/panel/` na porta
local (127.0.0.1) e no túnel do app pareado. Não é uma alternativa.

---

## 2. Caminho A (recomendado) — NoleKat 4.4.2, a ROM mais leve que realmente funciona

NoleKat = stock 4.4.2 da Samsung sem KNOX, sem bloatware, já com root. É o máximo de
leveza que esse tablet aceita sem perder estabilidade, Wi-Fi, 3G e câmera.

### 2.1 Arquivos

| Arquivo | Onde |
|---|---|
| `NoleKat_T211_v1.0.zip` (567 MB) | https://androidfilehost.com/?w=files&flid=22232 |
| `NoleKat.T211.v1.1.update.zip` (5,5 MB) | mesma pasta acima (flashar depois do v1.0) |
| `T211.TWRP.2.7.1.0.KK.tar.md5` | https://androidfilehost.com/?fid=5649633102268467901 |
| Odin 3.13.3 | https://xdaforums.com/t/tutorial-how-to-use-odin-and-all-its-functions-explained-noob-friendly.4540331/ (link direto no 1º post; passe o antivírus antes) |
| Driver USB Samsung | instale o Samsung Smart Switch (traz o driver) |
| Firmware stock (plano B) | https://samfw.com/firmware/SM-T211 |

Use o TWRP **2.7.1.0.KK**: ele se identifica como `lt023g`, então o instalador do NoleKat
passa na verificação de modelo. O TWRP 3.x do twrp.me se identifica como `lt02` e pode
recusar o zip com erro de `assert`.

### 2.2 Antes de formatar: salve o SIM Dashboard

O APK que funciona no 4.4.2 não está mais na Play Store para essa versão. Se você apagar
sem guardar, perde o app. Com o tablet conectado e a depuração USB ligada:

```powershell
adb devices
adb shell pm path de.stryder_it.simdashboard   # anote o caminho (pode haver split_*.apk)
adb pull /data/app/de.stryder_it.simdashboard-1/base.apk  SimDashboard-base.apk
adb backup -apk -shared -all -f backup-tab3.ab  # backup completo (funciona no 4.4)
```

Guarde também as fotos/documentos da memória interna (o format apaga tudo).

### 2.3 Gravar o TWRP (Odin)

1. Tablet desligado. Entre em **Download Mode**: `Vol-` + `Home` + `Power`, solte e confirme com `Vol+`.
2. Abra o Odin, conecte o cabo USB (porta traseira, cabo de dados). O Odin deve mostrar `Added`.
3. Em **AP** (ou PDA) selecione `T211.TWRP.2.7.1.0.KK.tar.md5`.
4. Aba **Options**: deixe **Auto Reboot desmarcado** e **F. Reset Time marcado**.
5. **Start** → espere `PASS`/`RES OK`.
6. Desconecte, segure `Vol+` + `Home` + `Power` até entrar no **TWRP** (não deixe iniciar o Android,
   senão a recovery stock volta).

### 2.4 Gravar a ROM

1. Copie `NoleKat_T211_v1.0.zip` para a memória interna (ou cartão SD) antes de entrar no TWRP.
2. TWRP → **Wipe** → **Format Data** → digite `yes` (isso apaga tudo e remove criptografia).
3. **Install** → selecione `NoleKat_T211_v1.0.zip` → deslize para flashar.
4. Sem reiniciar, flash o `NoleKat.T211.v1.1.update.zip`.
5. **Reboot System**. Primeiro boot leva de 5 a 10 minutos. Não desligue.

### 2.5 Deixar ainda mais leve (opcional)

```powershell
adb shell pm list packages | findstr /i "samsung knox chat on video hub"
adb shell pm uninstall --user 0 com.samsung.android.<pacote>
```

No tablet: Configurações → Opções do desenvolvedor → **Escala de animação = 0,5x** (as 3 opções),
e desative apps que não usa em Configurações → Aplicativos.

---

## 3. Caminho B (só se quiser testar) — LineageOS 14.1

**Expectativa realista: bootloop.** Todos os builds de 2017 foram marcados como NOT BOOTING.

| Arquivo | Onde |
|---|---|
| `lineage-14.1-20170723-UNOFFICIAL-lt023g-build2.zip` | https://androidfilehost.com/?fid=889764386195918034 |
| TWRP 3.7.0 / 3.6.2 para `lt02` | https://twrp.me/samsung/samsunggalaxytab370.html |

Antes de começar, baixe o firmware stock em samfw.com e deixe o Odin pronto. Para voltar:
Download Mode → Odin → **AP** = firmware `.tar.md5` → Start (marque Auto Reboot).

Se o zip falhar com erro de modelo, edite `META-INF/com/google/android/updater-script`
removendo a linha `assert(getprop("ro.product.device")...)`.

---

## 4. PhoneBox

### No PC (agora)

```powershell
irm https://raw.githubusercontent.com/ersinkoc/phonebox/main/setup.ps1 | iex
```

Abre em `http://127.0.0.1:8765`. Depois: **General → Wi-Fi & Tailscale → "Let the phone connect
without the USB cable" → Save → Restart to apply**. Em seguida **Pair a phone over Wi-Fi** e
escaneie o QR com o app. Porta 8766 (libere no firewall do Windows).

APK do app já está nesta pasta: `PhoneBox-0.10.13.apk` (3,3 MB).

### Onde rodar o app

- **Não** roda no SM-T211 (Android 4.4.2).
- Qualquer celular/tablet **Android 6+** na mesma rede Wi-Fi serve; 7" a 10" fica melhor como painel.
- Wi-Fi puro dispensa cabo e depuração USB; o pareamento é por QR.

---

## 5. Erros comuns

| Sintoma | Causa / solução |
|---|---|
| Odin não mostra `Added` | cabo só de carga ou driver ausente → instale Smart Switch, troque a porta/cabo |
| TWRP volta para a recovery stock | você deixou o Android iniciar; refaça com Auto Reboot desmarcado |
| `assert failed: getprop("ro.product.device")` | TWRP 3.x (`lt02`) + zip que exige `lt023g` → use TWRP 2.7.1.0.KK |
| Bootloop após a LineageOS | esperado nesse modelo → restaure o stock pelo Odin |
| SIM Dashboard sumiu | reinstale o APK que você salvou (`adb install-multiple` se houver splits) |

### Atualização automática e o zip único (Etapa 29 / 3.4.4)

O download agora é **um zip só**, com o programa completo: `SnoopView.exe`, as bibliotecas e
a pasta `www` do painel. Extraia em uma pasta fixa (ex.: `C:\SnoopView`) e rode o exe — não
há instalador e nada é gravado fora dessa pasta, com exceção do item de inicialização.

Para abrir junto com o Windows, clique com o botão direito no ícone da bandeja e marque
**Iniciar com o Windows**. Isso passou a valer também para a pasta extraída do zip.

**Atualizações.** O app confere sozinho se existe versão nova: 20 segundos depois de abrir e
depois de 6 em 6 horas. Se houver, baixa em segundo plano e o menu passa a mostrar
**Instalar <versão> e reiniciar…**. Um clique fecha o app por alguns segundos, troca os
arquivos e reabre. Seu layout, seus perfis e o histórico ficam como estão — `config.json`,
`history` e `Backups` nunca são sobrescritos.

No mesmo menu: **Verificar atualização agora** (na hora, sem esperar) e **Atualizar
automaticamente** (desliga a checagem e o download sozinho). A linha de estado abaixo do item
conta o que aconteceu: tudo em dia, baixando, pronta para instalar ou falhou. A aba Sistema do
painel também mostra esse estado, ao lado da versão do aplicativo.
