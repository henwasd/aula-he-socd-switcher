# AULA HE Control (v2.0.0)

Central de controle nativo para Windows (~185 KB, zero dependências externas) para teclados magnéticos **AULA / SONiX HE** (como o **AULA MINI60HE MAX**) usando o protocolo oficial **HID (`0xAA`/`0x55`)** tanto via **dongle 2.4GHz** quanto via **cabo USB**.

Interface moderna em tema **Gruvbox Dark** (navegação lateral, `Segoe UI`, teclado visual arredondado e barra de título escura), rápida, direta e sem navegador aberto em segundo plano.

> **Segurança / Anti-Cheat:** o aplicativo comunica apenas por pacotes HID oficiais de configuração com o teclado. Ele **não** intercepta teclas, **não** injeta inputs no Windows e **não** lê/escreve memória de jogos. Se mais de uma regra de processo estiver ativa, **Desativar SOCD** sempre tem prioridade de segurança (anti-VAC).

---

## As 5 abas do AULA HE Control

1. **`Geral & Automação`**
   - **Status e controle rápido do SOCD:** indicador visual grande na tela e ícone na bandeja (**Vermelho = LIGADO** / **Azul = DESLIGADO**).
   - **Indicador Visual no Teclado:** escolha exatamente quais teclas do teclado (ex.: desenho de coração ou indicador personalizado) mudam de cor/brilho quando o SOCD liga ou desliga.
   - **Perfis ilimitados:** crie, duplique, renomeie, exclua ou capture perfis inteiros direto do teclado (`profiles/*.json`).
   - **Regras por processo:** associe qualquer `.exe` para alternar o SOCD e/ou trocar o perfil automaticamente ao abrir e restaurar ao fechar.

2. **`LEDs`**
   - **Modo Personalizado por tecla (2.4GHz + USB):** cor de fundo, pintura por tecla com mouse (clique/arrasto esquerdo pinta, direito apaga) e brilho individual pela roda do mouse (`0–100%`) com controle único de brilho (sem sliders duplicados).
   - **19 Modos Nativos do Firmware (2.4GHz + USB):** acesso direto aos efeitos salvos no teclado com ajuste de velocidade, brilho, direção e cor aleatória/fixa.
   - **Camada animada USB Live (`0x32`):** efeitos em tempo real (~25 FPS) sobre teclas fixadas quando conectado no cabo USB (em 2.4GHz entra automaticamente em standby silencioso).

3. **`Atuação / RT`**
   - Ponto de atuação individual ou em grupo (`0.10–3.80 mm`), com seleção rápida (**Todas (61)**, **WASD**, **Movimento + Ctrl/Shift/Espaço** ou clique/arrasto).
   - **Rapid Trigger (ON/OFF)**, sensibilidade de pressionamento e soltura (`0.02–2.00 mm`), **Continuous Rapid Trigger (`IsWholeFast`)** e **Modo Turbo (`IsRampageMode`)**.

4. **`Teclas & SOCD`**
   - **Remapeamento visual em 1 clique** na **Camada Principal (`0x22`)** e **Camada FN (`0x26`)**: chips rápidos para Setas/Navegação, F1–F12, Mídia/Volume, Botões de Mouse, lista completa HID ou Desativar tecla.
   - **Editor Visual de Pares SOCD (Snap Tap):** clique diretamente em duas teclas no teclado para parear (ex.: `A ↔ D`, `W ↔ S`) com os 4 modos oficiais de prioridade (**Última tecla / Snap Tap**, **Prioridade Tecla 1**, **Prioridade Tecla 2** ou **Neutro**), integrado com a automação ON/OFF.

5. **`Desempenho`**
   - **Polling Rate:** `125`, `250`, `500`, `1000`, `2000`, `4000` ou `8000 Hz`.
   - **Energia sem fio (2.4GHz):** tempo de suspensão (`0–30 min`), **Modo Windows / macOS**, **NKRO**.
   - **Travas rápidas:** desabilitar tecla Windows, Alt+Tab e Alt+F4.
   - **Zonas mortas e estabilidade:** Top/Bottom Deadzone (`0.00–1.00 mm`), **Modo Estabilidade** e **Auto-Calibração Adaptativa**.

---

## Teclados suportados (protocolo AULA / SONiX HE)

| Modo | Vendor ID (VID) | Product ID (PID) | Interface HID (UsagePage / Usage) | Exemplos |
|---|---|---|---|---|
| **Dongle 2.4GHz** | `0x0C45` | `0xFEFC`, `0xFEFE` (e variantes `0x0C45`) | `0xFF80:0x0001`, `0xFF80:0x0071`, `0xFF68:0x0061` | AULA MINI60HE MAX (2.4GHz), modelos 2.4GHz SONiX |
| **USB Cabeado** | `0x0C45` | `0x80A1`, `0x80A2`, `0x80B2`, `0x8032` (e outros `0x0C45`) | `0xFF68:0x0061` | AULA MINI60HE MAX (USB), MINI60/68 HE |
| **USB Cabeado** | `0x38A6` | `0x2710`–`0x2908` (qualquer PID `0x38A6`) | `0xFF68:0x0061` | Teclados magnéticos AULA HE (`0x38A6`) |

> Testado ao vivo em hardware real no **AULA MINI60HE MAX (Firmware 1.53)** tanto via **dongle 2.4GHz (`0x0C45:0xFEFC` / `0xFF80`)** quanto via **cabo USB (`0x0C45:0x80A1` / `0xFF68`)**.

---

## Download e Instalação

1. Acesse a aba **[Releases](../../releases)** e baixe:
   - **`AulaSocdSwitcher-Setup.exe`** *(recomendado)* — instalador em `%LOCALAPPDATA%\Programs\AulaSocdSwitcher` (sem Admin), migra automaticamente perfis da v1.x preservando backup em `profiles/_legacy_backup/`, cria atalhos e configura inicialização na bandeja (`--minimized`).
   - **`AulaSocdSwitcher.exe`** — versão portátil standalone (sem instalação).
2. Ao minimizar (`_`) ou fechar (`X`), o programa vai direto para a bandeja do sistema perto do relógio.

---

## Comandos CLI (opcional)

```powershell
AulaSocdSwitcher.exe --minimized     # Inicia minimizado na bandeja (usado no boot do Windows)
AulaSocdSwitcher.exe --list          # Lista teclados suportados conectados
AulaSocdSwitcher.exe --status        # Mostra conexao, firmware e bateria
AulaSocdSwitcher.exe --cs2           # Desliga SOCD no perfil ativo agora
AulaSocdSwitcher.exe --normal        # Liga SOCD no perfil ativo agora
AulaSocdSwitcher.exe --save-normal   # Captura estado atual do teclado para o perfil Padrao
```

---

## Compilação local e CI/CD

Requer apenas Windows 10/11 (usa `dotnet` SDK ou `csc.exe` do .NET Framework 4.x já embutido no Windows):

```powershell
.\build.ps1
```

Os executáveis são gerados em `dist\AulaSocdSwitcher.exe` e `dist\AulaSocdSwitcher-Setup.exe`.
O workflow [`.github/workflows/build.yml`](.github/workflows/build.yml) compila e valida `--help` na `main` e publica Releases automaticamente em tags `v*`.
