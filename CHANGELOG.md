# Changelog

Todas as mudanças notáveis do **Nuvra Dock** serão documentadas neste arquivo.

---

## [1.4.1] — 2026-12-29

### Novidades
- **Desempenho abre sozinha com o jogo:** quando um jogo abre no PC, o painel vai de qualquer tela para a Desempenho no modo Jogo, uma vez por jogo aberto, e volta para a tela anterior quando ele fecha, a menos que você tenha trocado de tela. Não acontece durante o StandBy. Dá para desligar em Studio › Apps e jogos › Telas do painel.
- **Jogando agora em todas as lojas:** além de Steam, Epic e Xbox, reconhece jogos do EA app, Ubisoft, GOG, Riot e Battle.net, e os da Epic instalados pelo launcher novo.
- **Tema Brutalista Escuro:** o desenho do Brutalista em fundo escuro, com contorno creme, sombra branca e detalhes em laranja.

### Melhorias
- **De 28 para 19 temas:** saíram 10 que eram parecidos com outros (Apple StandBy, Nothing/LED, Espresso Gold, Solar Coral, Gaming HUD, Nest Hub Clean, Ocean Mint, Malha Aurora, Cyber Violet e Matcha Cream). Quem usa um deles passa sozinho para Personalizado, com as mesmas cores.
- **Modo Jogo:** o tempo de jogo conta desde que o jogo abriu, mesmo se o Nuvra reiniciar. A temperatura da CPU e da GPU fica verde abaixo de 75 °C, amarela de 75 a 84 °C e vermelha a partir de 85 °C.
- **StandBy útil com o PC desligado:** o celular passa a buscar a previsão direto no Open-Meteo, com a cidade definida no Studio, e o rodapé do StandBy mostra o clima das próximas horas e o próximo compromisso. Quando o PC volta, tudo volta a vir dele. Se o app for reaberto com o PC desligado, ele ainda espera o PC.
- **Agenda explicada no Studio:** Studio › Geral › Calendários traz o passo a passo do Google Agenda e confere o endereço na hora: diz se funcionou e quantos compromissos achou, ou por que o link não serve (de incorporar, de compartilhar, público) e qual copiar.
- **Spotify explicado no Studio:** Studio › Apps e jogos traz o passo a passo para criar o Client ID, com o Redirect URI pronto para copiar antes de conectar, avisa que o Spotify exige conta Premium e mostra quando a conexão deu certo.

### Correções
- **Texto legível sobre o papel de parede:** a cor do texto, do relógio e dos dois-pontos segue o brilho da foto, em qualquer tema. Se a foto for clara demais para texto claro, ela escurece só o que falta. A troca vale só na tela inicial; antes, com Escurecer em 50% ou mais, os títulos das outras telas sumiam nos temas claros.
- **Detalhes dos temas:** ficaram legíveis o texto do botão Iniciar Foco, o ícone do clima no StandBy com tema claro e os dias e horários da Agenda. O gráfico de Rede não passa mais por cima do texto, as miniaturas dos temas aparecem certas no Studio e a cena ativa do OBS fica destacada.
- **Gráfico da GPU** não cobre mais a linha da VRAM.
- **Studio › Apps e jogos** ficava incompleta, sem Spotify, Plex e Discord, quando a página era recarregada nessa tela.

---

## [1.3.0] — 2026-12-27

### Melhorias
- **Céu de verdade na tela Clima:** o sol, a lua (com a fase real) e as nuvens aparecem atrás dos cartões conforme o tempo. A chuva cai em três distâncias, com respingos nos cartões; a tempestade tem clarões suaves, com 15 a 40 segundos entre eles, e a neve tem flocos. No modo leve há menos gotas e nenhum clarão.
- **Modo Jogo automático:** com a tela Desempenho aberta, o painel muda de Trabalho para Jogo quando um jogo da Steam, da Epic ou do Xbox abre no PC, e volta quando ele fecha. Se você tocar em Trabalho durante o jogo, ele fica assim até o jogo fechar. Dá para desligar em Studio › Apps e jogos › Telas do painel.
- **Temperatura do processador mais fácil de ativar (Windows):** Studio › Geral › Temperatura do processador diz o que falta no LibreHardwareMonitor e mostra o passo a passo. Sem ele, o card CPU avisa onde ativar, em vez de só esconder o número. O modo Jogo também passa a mostrar a temperatura do processador.
- **Tela do Spotify sem conta conectada:** a coluna da direita mostra um convite "Veja o que vem a seguir"; um toque abre o Studio no PC para conectar a conta. Antes a tela ficava igual ao player padrão, só com o verde.

### Correções
- **Clima:** com poucas nuvens de dia, o céu fica azul em vez de cinza. Neve aparece como "Neve"; antes a tela dizia "Céu limpo".
- **Fundo da tela Mídia na cor da capa:** o fundo quase não acompanhava o álbum, porque usava a média das cores (que virava cinza) num brilho fraco atrás da capa. Agora a cor mais forte da capa cobre a tela toda, com o brilho limitado para o texto continuar legível. Se a capa não carrega, a cor do álbum anterior não fica mais presa.
- **Spotify com a fila:** o volume ficava por cima da coluna "A seguir". Agora ele desce para baixo dos botões quando a coluna aparece.

---

## [1.2.0] — 2026-12-11

### Novidades
- **Mídia vira a tela do Spotify:** quando o Spotify toca no PC, a tela Mídia ganha o visual dele (capa, controles e barra em verde). Não precisa conectar a conta, porque o Windows informa qual app está tocando. Com a conta conectada no Studio, aparece também a fila "A seguir", e tocar numa faixa faz ela tocar. Dá para desligar em Studio › Apps e jogos › Telas do painel.
- **Tela Atalhos pode virar OBS ou Discord:** em Studio › Apps e jogos › Telas do painel você escolhe o que a tela Atalhos mostra.
  - **OBS:** Gravar, Transmitir, Pausar e Microfone, acesos conforme o estado e com o tempo de gravação ou de live, além das cenas em botões.
  - **Discord:** quem está no canal (quem fala acende; quanto menos gente, maior o avatar), o servidor no topo, Mudo, Ensurdecer e Sair do canal.
  - **App fechado:** os atalhos voltam com um aviso, e um botão no topo alterna entre o app e os atalhos.
- **Tela Jogos:** a tela Atalhos também pode virar Jogos, com os jogos instalados no PC (Steam, Epic, GOG, Ubisoft, EA, Riot, Battle.net e Xbox). Não precisa conectar conta.
  - **Capas:** as da Steam vêm do próprio PC. Para os outros launchers, o Nuvra procura a capa pelo nome do jogo na loja da Steam e guarda no PC; sem capa, aparece o ícone do jogo. Dá para desligar a busca no Studio.
  - **Jogando agora:** com um jogo aberto, a tela mostra a capa grande, o tempo de jogo e GPU, CPU, temperatura e ping, e os outros jogos ficam numa faixa embaixo.
  - **Abrir jogos pelo celular:** fica desligado por padrão. Ligado em Studio › Apps e jogos, tocar num jogo abre ele no PC pelo launcher dele.
- **Apps e jogos no Studio:** o Nuvra encontra OBS, Steam, Spotify, Discord e Plex no PC e põe teclas prontas no Stream Deck. Os textos dizem o que funciona sem conectar e o que a conexão acrescenta. Criar o app do Discord é grátis; cada pessoa cria o seu porque o Discord só libera esse controle para o dono do app e os testadores dele.
- **Conectar sem cabo com código de 6 dígitos:** no Android 11 ou mais novo, use Depuração por Wi-Fi › Parear com código. O Nuvra acha o celular e a porta na rede sozinho.
- **Otimizar celular para painel:** desativa, de forma reversível, uma lista curta de apps de fábrica de propaganda, telemetria ou sem uso num painel. Nada é apagado, e Desfazer tudo liga os apps de volta.
- **Painel do celular em 21 idiomas**, seguindo o idioma escolhido no Studio.
- **Studio reorganizado:** a barra lateral agora tem Páginas, Atalhos, Temas, Celular, Tela, Apps e jogos e Geral, para achar cada ajuste mais rápido.

### Correções
- **StandBy com o PC desligado ligado por padrão:** antes ele vinha desligado, e o celular ficava esperando sem entrar no StandBy. Quem já tinha a configuração antiga passa a ter a opção ligada uma vez; se desligar depois, ela fica desligada.
- **Wi-Fi não reconectava depois de reiniciar o PC** quando o celular tinha mudado de IP. Agora o agente procura o celular na rede (mDNS) e lembra qualquer celular pareado por Wi-Fi.
- **Iniciar com o Windows:** o atalho de inicialização é criado já na primeira execução, e não só pelo instalador.
- **O 8 no relógio Contorno** não mostra mais as linhas internas.
- **Clima marcava "Pancadas de chuva" com sol:** a condição atual vinha da previsão da hora seguinte. Agora só mostra chuva quando está chovendo de fato.
- **Painel avisa quando o PC cai:** em vez de "PC conectado" com ponto vermelho, aparece "PC desconectado".
- **Nome antigo:** a bandeja, as mensagens e o Studio mostram só "Nuvra Dock".
- **Nuvra fechando sozinho depois de dias ligado:** um erro num serviço não derruba mais o agente, o log é rotacionado, a conexão ADB continua tentando, e o painel reabre se o Android fechar o app (no máximo 3 vezes por hora).
- **Contraste com papel de parede:** os temas escuros ficam legíveis em cima de papéis de parede claros.

### Design
- **Movimento:** as trocas de tela, de estado e os toques seguem os tempos e as curvas do DESIGN.md, e respeitam a opção de reduzir movimento do sistema.

### Segurança
- **Studio exige a chave do Studio:** o `127.0.0.1:8765` aceitava qualquer programa local que não mandasse `Origin`/`Sec-Fetch-*`, inclusive de outra conta do computador, que podia rodar comandos como você (`/api/shortcuts/test`) ou ler o token LAN (`/api/pair`). Agora toda requisição precisa da chave em `studio.key` (cookie `HttpOnly; SameSite=Strict` ou header `X-NuvraDock-Studio`). O ícone do Nuvra Dock abre o Studio autenticado por um código de uso único; digitando o endereço, a página pede a chave. No Linux e no Windows, conexões de outra conta do SO são recusadas mesmo com a chave.
- **Cabeçalhos do celular sem token na porta 8770:** um `GET /` sem token vindo da LAN podia marcar o celular como conectado, criar telefones falsos e trocar a versão do app (escondendo atualizações). Agora só requisições autenticadas mudam esse estado, e a lista de telefones tem limite de 64.
- **Token do app Android:** a `MainActivity` exportada aceitava `url` e `auth_token` de qualquer app e mandava o token para qualquer porta loopback ou IP privado. Agora o token só chega pela entrada `.PairEntry` (protegida por `DUMP`, só o adb), só vai para `127.0.0.1:8770` ou o host LAN pareado, e só depois do agente provar que conhece o token (`/api/phonedesk/hello`). O painel não guarda mais o token em `localStorage` dentro do app. **Atualize agente e app juntos:** o app novo não entrega o token a um agente antigo, que não responde a prova. Um agente novo com o app antigo ainda abre o painel pelo cabo (do jeito antigo) até o app ser atualizado. Se o agente demora a responder a prova (Wi-Fi lento, PC reiniciando), o app tenta de novo em vez de abrir o painel sem token.
- **Studio já logado pelo instalador:** `install.ps1`/`install.sh` abrem o Studio pelo próprio programa (código de uso único), sem cair na página da chave.

---

## [1.1.0] — Nuvra 1.0

Primeira versão final do Nuvra Dock. O número técnico é `1.1.0` para que quem está na `1.0.9` receba a atualização sozinho (o PC e o celular comparam números, e `1.0.0` seria menor que `1.0.9`). Ela reúne o redesenho da `1.0.9` com os ajustes abaixo.

### Novidades
- **Jogando agora na tela Jogo (Desempenho):** quando um jogo está rodando no PC, aparece no topo uma faixa com a capa, o nome, a loja e há quanto tempo você está jogando. Reconhece jogos da **Steam** (capa da biblioteca), da **Epic Games** e do **Xbox / PC Game Pass** (logo ou ícone do jogo). Tudo é lido no próprio PC, sem conta e sem internet; quando nada roda, a tela fica como antes.

### Correções
- **Atualização do agente travava com "acesso negado":** se um `NuvraDockAgent.exe.old` de uma atualização anterior ainda estivesse preso por um processo antigo, a atualização inteira falhava. Agora o arquivo antigo vai para outro nome e é apagado depois.
- **Atalhos do Nuvra Dock:** a instalação cria atalhos no **menu Iniciar** e na **Área de Trabalho** (antes só ia para a inicialização do Windows). Quem já tem o agente instalado ganha os atalhos depois de atualizar. Se você apagar o da Área de Trabalho, ele não volta.

### Design
- **Relógio de volta ao tamanho e ao negrito do original** em todos os temas e layouts. Na 1.0.9 ele tinha ficado fino e até 30% menor no Minimalista e no Painel Glass.
- **Relógio empilhado centralizado** com a data embaixo nos 4 layouts, como no original.
- **Painel Glass:** o vidro agora abraça o relógio e o clima, sem caixa vazia em volta e sem cortar o texto do clima.

### Novidades
- **Efeito vidro líquido em qualquer tema** (Studio › Temas › Relógio & Layout): cards translúcidos com desfoque e brilho na borda, usando as cores do tema escolhido. O tema Vidro Líquido continua existindo. No modo leve, o desfoque dá lugar a um fundo fixo.

## [1.0.9]

### Correções
- **Tela escura em vez do StandBy com o PC desligado:** a reconexão automática da `1.0.8` recarregava a página pelo outro caminho (cabo ↔ Wi-Fi) após 30 s sem resposta. Com o PC desligado, nenhum caminho responde, e o app ficava numa página de erro escura, sem o painel e sem o StandBy. Agora o app só troca de caminho se o PC responder lá (teste de 2,5 s em `/api/state`, pela nova função nativa `reconnectIfReachable`). O painel só pede a reconexão a apps que fazem esse teste, então com o agente `1.0.9` nem o app `1.0.8` fica mais com a tela escura.
- **App fechava se o navegador interno travasse:** num painel ligado por dias, o processo da página pode morrer (falta de memória ou atualização do WebView). Antes o app inteiro fechava e só voltava quando o PC reconectasse; agora ele refaz a tela e recarrega o painel sozinho.
- **"Carregando clima..." para sempre:** o painel agora diz o motivo: "Defina a cidade no Studio", "Cidade não encontrada" ou "Clima indisponível" (sem internet no PC). Uma cidade com erro de digitação não mostra mais, em silêncio, o clima de Juiz de Fora com o nome digitado, e as novas tentativas vão espaçando até 5 min.
- **"Carregando saída de áudio..." para sempre** quando a consulta falhava: agora mostra "Saída de áudio indisponível" ou "Nenhuma saída de áudio".

### Novidades & Melhorias
- **Sem cidade padrão:** instalações novas não vêm mais com Juiz de Fora fixo; o painel pede a cidade no Studio. Quem já tem uma cidade salva não muda nada. As coordenadas escolhidas na busca de cidade do Studio passam a ter prioridade sobre o nome.
- **Bateria:** agenda, notícias e saída de áudio também deixam de consultar o PC com a tela do celular apagada e atualizam ao acender.

### Novo visual (redesenho)
- **Telas do celular redesenhadas:** barra de topo igual em todas as telas, Início como resumo (clima, próximo compromisso, o que está tocando), teclas do Stream Deck coloridas com ícone grande e subtítulo opcional, Mídia com o fundo da capa e uma tela útil quando nada toca, Desempenho com mini-gráficos e temperatura, Agenda em linha do tempo. Os pontinhos no rodapé e o arrastar continuam.
- **Nova tela de Clima:** céu que muda com o tempo e a hora, previsão das próximas 10 horas e dos próximos 7 dias, sensação, umidade, vento e índice UV.
- **Temas com identidade própria:** cada tema sugere um relógio que combina (dá para trocar); 3 relógios novos (Monoespaçado, Arredondado, Degradê) e 4 temas novos (Vidro Líquido, Expressivo, Brutalista, Malha Aurora). Sunset, Ocean, Solar, Cyber Violet, Gaming HUD, Vidro Líquido e Malha Aurora vêm numa versão sóbria; a versão colorida volta com a opção **Cores vibrantes**.
- **Modo leve:** em celular fraco o painel troca desfoques por fundos fixos (automático, sempre ligado ou desligado).
- **Botões de volume do celular:** podem trocar de tela, mudar o volume do PC ou ficar como volume do celular (Studio › Geral).
- **Studio novo:** segue o modo claro/escuro do Windows e usa a cor de destaque do tema; edição da tecla ao lado com prévia do celular; barra de salvar; assistente de primeira execução em 3 passos (conectar o celular, cidade e tema, atalhos).
- **Studio no idioma do computador:** tudo no mesmo idioma, em 21 idiomas, sem mistura com português. Os atalhos que vêm prontos (Navegador, Arquivos…) aparecem traduzidos enquanto não forem renomeados, no Studio e no celular.

### Design
- **Home sem cidade:** some o sol e o "--°"; fica só o aviso "Defina a cidade no Studio". O ícone e a temperatura voltam quando o clima chega.
- **Card Rede:** com o PC conectado mas sem internet, mostra "Sem internet" em vermelho em vez de "ONLINE" ao lado de "100% LOSS". A latência aparece como "Internet 12 ms", a perda como "x% perda", e o PC fora do ar como "PC offline".
- **Nome da CPU mais curto:** "Intel(R) Core(TM) i7-9700 CPU @ 3.00GHz" vira "Intel Core i7-9700", sem cortar no meio.
- **Studio › Atalhos com os mesmos ícones do celular:** as teclas do Studio usam a mesma regra de ícone e cor do Stream Deck do celular (e o ícone real do programa, quando houver). O campo de emoji saiu do editor, porque o celular nunca o usou.
- **Relógio no topo de todas as telas:** Deck, Mídia e Hardware ganharam o mesmo relógio discreto que já existia no Pomodoro e na Agenda.

---

## [1.0.8]

### Segurança
- **Rotas liberadas pela rede local** limitadas às que o painel usa.
- **APK assinado com chave de release privada:** o `release.yml` deixou de assinar o `NuvraDock.apk` só com o `android/app/debug.keystore` commitado (senha pública `android`), que permitia a qualquer pessoa gerar APKs com a mesma assinatura. A chave nova vem dos secrets `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` e `ANDROID_KEY_LINEAGE_BASE64`, e o `debug.keystore` foi removido do repositório. A troca usa **rotação de chave** (APK Signature Scheme v3): no Android 9 ou mais novo o app passa a confiar só na chave nova. Veja `docs/ANDROID_SIGNING.md`.

### Correções
- **Tela preta ao abrir pelo ADB Wi-Fi:** com o celular conectado só por ADB Wi-Fi não existe `adb reverse`, então o app abria `127.0.0.1` e ficava escuro. Agora o agente abre o app pelo IP do PC na rede (`http://<IP do PC>:8770/`), já com o token, e reconhece o celular pelo serial (`ro.serialno`) também no Wi-Fi; se o mesmo aparelho estiver no cabo, o cabo tem preferência.
- **Ícones dos atalhos e capa do álbum:** `/api/shortcuts/icon` e `/api/art` eram carregados por `<img>` sem o token e davam `401` na porta `8770`; agora são buscados com o token.
- **Relógio Flip ilegível nos temas claros** e formato 12h "automático" ignorado (agora com selo AM/PM e sem zero à esquerda).
- **Papel de parede** que falhava ao carregar agora tenta de novo; **CSS personalizado** passa a valer em qualquer tema.
- **Brilho do modo StandBy** não fica mais preso depois de recarregar a página.
- **Papel de parede com token no painel:** a imagem de `/api/wallpaper` agora é buscada com o token Bearer (via `fetch`) em vez de um `url()` CSS sem autenticação, que passou a falhar desde que a `1.0.7` tornou o token obrigatório também em loopback na porta `8770`.
- **Instalador do Windows (`install.ps1`) no PowerShell 5.1:** removido o BOM UTF-8 e o script foi envolvido em um scriptblock para funcionar com `irm | iex`; os arquivos extraídos passam por `Unblock-File` e o instalador explica o bloqueio do Controle Inteligente de Aplicativos do Windows 11.
- **Reconexão do ADB por Wi-Fi após reiniciar o PC:** aparelhos já memorizados em `wifi-adb-devices.json` voltam a ser reconectados (`adb connect IP:5555`) mesmo com `lan.adbWifiAuto` desligado. O provisionamento de um celular novo via `adb tcpip 5555` continua sendo opt-in.
- **Lista de celulares no Studio:** a lista é recarregada sozinha quando um aparelho conecta ou desconecta.

### Novidades & Melhorias
- **Reconexão automática do painel:** após 30 s sem resposta do PC o painel tenta reconectar sozinho (alternando entre USB e o endereço da rede).
- **Deck com botões quadrados** e grade centralizada.
- **Studio:** as opções de tema repetidas em Geral › Display foram escondidas; ficam só em Temas.
- **Painel abre ao conectar:** `display.openOnConnect` passa a vir **ativado por padrão**, acordando o celular e abrindo o Nuvra Dock quando ele conecta por USB ou ADB Wi-Fi.
- **Telemetria e Agenda/Feeds com o tema ativo:** as duas páginas do painel agora seguem as cores, a tipografia e o layout do tema selecionado.
- **Documentação do Windows 11:** `README.md` e `README.en.md` explicam o aviso do Controle Inteligente de Aplicativos e trazem a instalação manual com `Unblock-File`.
- **Guia macOS & Linux atualizado:** `docs/MAC_LINUX_IMPLEMENTATION_GUIDE.md` corrigido para a versão atual e para o comportamento real das portas (token obrigatório também em loopback na `8770`).

### Atenção ao atualizar
- **App Android atualiza sem desinstalar:** graças à rotação de chave, a `1.0.8` instala por cima da `1.0.7` e anteriores, tanto pelo agente quanto manualmente.
- **ADB Wi-Fi sem cabo:** o celular precisa alcançar a porta `8770` do PC pela rede; se o firewall bloquear, libere a porta na rede privada.
- **`openOnConnect`:** o novo padrão só vale para um `config.json` que ainda não tenha o campo `display.openOnConnect`. Se você prefere que o painel não abra sozinho, desligue a opção no Studio ou defina `"openOnConnect": false` em `display`.
- **ADB Wi-Fi:** se você não quer que o agente reconecte aparelhos memorizados, remova-os de `wifi-adb-devices.json` (na pasta de configuração) ou desative a LAN.

### Interno
- `ci.yml` passa a rodar apenas manualmente (`workflow_dispatch`) enquanto o faturamento do GitHub Actions estiver desativado.

---

## [1.0.7]

### Segurança
- **Bloqueio de rotas administrativas e token obrigatório em loopback na porta `8770` (afeta versões `1.0.1` a `1.0.6`; recomenda-se atualizar):** corrigida a falha presente desde a introdução do `adb reverse tcp:8770` na `1.0.1`, em que conexões em loopback na porta `8770` podiam chamar `PUT /api/settings` e demais rotas administrativas sem restrição. A porta `8770` agora aplica `Lan.AllowedOverLanWeb` (bloqueando `/api/settings`, `/api/update/*` e `/api/restart` com `403`) e exige o token Bearer de 256 bits também em loopback, entregue ao app Android via extra `auth_token` da intent (`am start`).
- **Validação obrigatória de SHA-256 nos instaladores e no `UpdateService`:** removido o `catch` permissivo no `install.ps1`, o fallback silencioso no `install.sh` e alterado `requireSums = true` como padrão em `UpdateService.VerifiedDownloadAsync`. Qualquer falha ao baixar `SHA256SUMS-*.txt`, entrada ausente ou hash divergente aborta a operação.
- **ADB `platform-tools` pinado com SHA-256:** `AdbReverse.cs`, `install.ps1` e `install.sh` agora baixam a versão fixa `platform-tools_r37.0.3` validada por SHA-256 (pinado por hash calculado em 2026-12-02, com SHA-1 conferido no `repository2-3.xml` do Google), abortando em qualquer divergência.
- **Rate limit contra força bruta (`AuthRateLimiter`):** bloqueio HTTP `429` por 5 minutos após 10 falhas de token em 60 s por IP nas portas `8766` e `8770`, permitindo a passagem de requisições com token válido durante o bloqueio para evitar DoS em loopback (`adb reverse`).
- **Privacidade e padrões opt-in:** `lan.adbWifiAuto` (`adb tcpip 5555`) e `codexBar.enabled` (`QuotaMonitor`, que lê `~/.claude/.credentials.json` e consulta `api.anthropic.com/api/oauth/usage`) passam a vir **desativados por padrão**, com aviso explícito no Studio. Adicionada opção `lan.webBindAddress` para restringir o bind da porta `8770` a uma única interface.
- **XSS, CSP e endurecimento do app Android (`com.nuvradock.app`):** substituído `al.innerHTML` por `textContent` no alerta de clima (`index.html`/`panel/index.html`); adicionados headers `Content-Security-Policy` (`frame-src`, `object-src`, `base-uri`, `frame-ancestors`) e `X-Content-Type-Options: nosniff` nas páginas HTML do agente; `android:allowBackup="false"`, `network_security_config.xml` limitando as CAs confiáveis às do sistema (o tráfego cleartext continua permitido pelo SO para suportar IPs privados na LAN), validação de origem confiável dentro de `NuvraDockNative.getAuthToken()` e restrição exata de faixas de IP em `isTrustedPanelUrl` (`127.0.0.1`, `10/8`, `172.16/12`, `192.168/16`, `100.64/10` e `*.local` de rótulo único).

### Atenção ao atualizar
- **Novos padrões em `config.json` existente:** ao atualizar a partir de `1.0.6` ou anterior, um `config.json` que não contenha os campos `lan.adbWifiAuto` nem `codexBar.enabled` assume automaticamente os novos padrões seguros (`false` para ambos).
- **Como reativar se você usava esses recursos:**
  - **ADB Wi-Fi automático (`adb tcpip 5555`):** no Studio (`http://127.0.0.1:8765/`), vá em **Geral › Wi-Fi & Tailscale** e ative *Provisionar `adb tcpip 5555` ao conectar USB* (ou defina `"adbWifiAuto": true` em `lan` no `config.json`).
  - **Monitoramento de cotas de IA (`QuotaMonitor`):** no Studio, vá em **Geral** e ative *Ativar monitoramento de cotas de IA* (ou defina `"enabled": true` em `codexBar` no `config.json`).

### Novidades & Melhorias
- **Desinstalação oficial nas 3 plataformas:** `NuvraDockAgent --uninstall [--purge]`, `install.ps1 -Uninstall [-Purge]` e `install.sh --uninstall [--purge]`, com trava de segurança contra caminhos vazios ou fora das pastas oficiais do Nuvra Dock.
- **Documentação alinhada ao código:** `README.md`, `README.en.md` e `SECURITY.md` atualizados com o comportamento real de cada porta/protocolo, lista completa de conexões externas e integrações opt-in, e registro da limitação conhecida do `?token=` na URL LAN.

---

## [1.0.6]

### Novidades & Melhorias
- **Clima reconciliado (`MET.NO + Open-Meteo`):** consulta paralela ao MET Norway (Yr.no) + Open-Meteo, filtrando ruído numérico de chuvisco (`< 0.15 mm`), exibindo velocidade real do vento (`wind_speed_10m` em vez de rajadas) e removendo falsos alertas de tempestade severa.
- **Papel de parede com redução de zoom (`50%` a `250%`) e enquadramento:** suporte a zoom-out abaixo de `100%` e seletor `Preencher tela (Cover)` / `Inteiro sem corte (Contain)` sincronizado na miniatura do Studio e no celular.
- **Auto-update blindado:** agente instalado prioriza `www/index.html` embutido, limpa arquivos web/APK órfãos na atualização, sobrescreve conflito/downgrade no Android (`versionCode` crescente) e sincroniza todos os 24 temas, 8 relógios e 4 layouts em `General › Display`.

---

## [1.0.5]

### Novidades & Melhorias
- **Temas, Relógios Modulares & Papel de Parede na Home:**
  - Adicionados 16 novos temas prontos no **Nuvra Dock Studio** (total de 24 presets).
  - Novos estilos de relógio (**Empilhado Vertical**, **Editorial Clássico** e **Matriz LED**) e novos layouts da Tela Inicial (**Minimalista Canto** e **Painel Glass**).
  - Correção do artefato de interseção no relógio **Vazado Duo Outline** usando `paint-order: stroke fill`.
  - Papel de parede exclusivo da Tela Inicial com controles ao vivo de **Posição Horizontal/Vertical**, **Zoom**, **Escurecer** e **Desfoque** direto abaixo da pré-visualização.
- **Clima Simplificado, Mais Fiel & Alerta Legível:**
  - Exibição limpa (`Cidade • Condição`) e layout Centralizado com clima no canto superior esquerdo e alerta logo abaixo em pílula translúcida de alto contraste.
  - Fallback automático de clima no `WeatherService` (Open-Meteo `Auto` → `icon_seamless` → consulta leve → `wttr.in`) e nova tentativa automática em `12s` no painel.
- **Documentação, Segurança & Release Multiplataforma:**
  - `README.md` bilíngue (`Português` / `English`), `CHANGELOG.md` dedicado, instruções de verificação `SHA-256`, aviso de segurança sobre ADB Wi-Fi e workflow automático de release para Windows, macOS e Linux.

---

## [1.0.4]

### Novidades
- **Instalação 100% Plug-and-Play (Windows, macOS & Linux):**
  - `NuvraDock.apk` agora vai embutido dentro do próprio executável `NuvraDockAgent` e também incluso nos pacotes `.zip` / `.tar.gz`.
  - **Auto-instalação do ADB (`Android Platform Tools`) oficial do Google:** se a máquina não tiver `adb`, o agente baixa e configura automaticamente em segundo plano.
  - Novos instaladores oficiais de 1 comando: `install.ps1` (Windows) e `install.sh` (macOS & Linux), com validação SHA-256 e inicialização automática.
  - Aviso claro no Studio quando o celular estiver aguardando toque em *"Permitir depuração USB"* (`unauthorized`).
- **Relógios Modulares Corrigidos & Alinhados na Home:**
  - Estilos de relógio (**Padrão**, **Placas Flip**, **Vazado Outline**, **Branco Puro**, **Analógico Suíço com segundos**) e layouts (**Com Agenda & Clima** e **Centralizado**) com posicionamento limpo e respeitando 100% as cores do tema ativo.
  - Seletor rápido de relógio e layout direto na aba **Temas** com pré-visualização ao vivo.
- **StandBy Puro com Brilho Real (Online & Sem Computador):**
  - Slider **Brilho do StandBy Puro** (`1%` a `100%`) comandando o brilho real no Android e a opacidade visual, salvo em `localStorage` para funcionar mesmo com o computador desligado.
  - Curva solar noturna opcional usando o brilho escolhido como teto diurno.
- **Wi-Fi Direto & Fallback Automático Pós-Reboot:**
  - Link direto e QR Code com token de autenticação prontos no Studio (`Geral › Wi-Fi`).
  - O app Android (`com.nuvradock.app` v1.0.4) salva automaticamente o fallback Wi-Fi na primeira conexão USB e reconecta pela rede mesmo após reiniciar o aparelho.
