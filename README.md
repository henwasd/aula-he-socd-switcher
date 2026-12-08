# AULA HE SOCD & Profile Switcher

Aplicativo nativo com interface gráfica para Windows (~65 KB, zero dependências) que permite **ativar/desativar o SOCD manualmente** e configurar **regras por processo** (quais jogos/apps devem desativar ou ativar o SOCD automaticamente) diretamente na memória do teclado via protocolo oficial **HID (`0xAA`/`0x55`)** — funcionando tanto no **dongle 2.4GHz** quanto no **cabo USB**, sem precisar abrir o navegador.

> **Segurança / Anti-Cheat:** o executável apenas envia o mesmo pacote oficial de configuração HID do AULA HUB diretamente ao teclado quando um processo configurado abre ou fecha. Ele **não** intercepta teclas, **não** injeta inputs no Windows e **não** lê/escreve memória de jogos.

---

## Principais recursos (v1.2+)

- **Instalador nativo para Windows (`AulaSocdSwitcher-Setup.exe`):**
  - Instala em `%LOCALAPPDATA%\Programs\AulaSocdSwitcher` (sem precisar de Admin/UAC), cria atalhos no Menu Iniciar e Área de Trabalho, ativa a inicialização automática com o Windows (`--minimized`) e registra desinstalador em *Configurações -> Aplicativos*.
- **Interface minimalista dark-mode + Bandeja do Sistema (System Tray):**
  - Barra de título escura nativa do Windows 11, alta nitidez DPI e janela compacta (`400 × 470`).
  - **Botão grande central:** 1 clique alterna entre **SOCD: LIGADO** e **SOCD: DESLIGADO**, com status e bateria do teclado no topo.
  - **Minimizar para a bandeja:** clicar em Minimizar (`_`) ou Fechar (`X`) envia direto para a bandeja de notificações (clique esquerdo no ícone reabre a janela).
  - **Regras por processo configuráveis:** adicione qualquer jogo/app (digitando ou pelo botão **"Escolher..."**), clique na tag para alternar entre **Desativar SOCD** e **Ativar SOCD**, ou remova no `×`.
  - **Prioridade de segurança anti-VAC:** se mais de um processo da lista estiver aberto ao mesmo tempo, qualquer regra ativa de **Desativar SOCD** tem prioridade sobre **Ativar SOCD**.
  - **Perfis completos (opcional):** em `Opções ▾`, salve `normal.json` e `cs2.json` para trocar também a **cor/LEDs por tecla** e **Game Mode** junto com o SOCD.

---

## Teclados suportados (protocolo AULA / SONiX HE)

O aplicativo faz descoberta automática de qualquer teclado magnético AULA/SONiX que utilize o protocolo HID `0xAA`/`0x55`:

| Modo | Vendor ID (VID) | Product ID (PID) | Interface HID (UsagePage / Usage) | Exemplos |
|---|---|---|---|---|
| **Dongle 2.4GHz** | `0x0C45` | `0xFEFC`, `0xFEFE` (e variantes `0x0C45`) | `0xFF80:0x0001`, `0xFF80:0x0071`, `0xFF68:0x0061` | AULA MINI60HE MAX (2.4GHz), modelos 2.4GHz SONiX |
| **USB Cabeado** | `0x0C45` | `0x80A1`, `0x80A2`, `0x80B2`, `0x8032` (e outros `0x0C45`) | `0xFF68:0x0061` | AULA MINI60HE MAX (USB), MINI60/68 HE |
| **USB Cabeado** | `0x38A6` | `0x2710`–`0x2908` (qualquer PID `0x38A6`) | `0xFF68:0x0061` | Teclados magnéticos AULA HE (`0x38A6`) |

> Testado ao vivo em hardware real no **AULA MINI60HE MAX (Firmware 1.53)** tanto via **dongle 2.4GHz (`0x0C45:0xFEFC` / `0xFF80`)** quanto via **cabo USB (`0x0C45:0x80A1` / `0xFF68`)**. Outros VID/PIDs compatíveis podem ser adicionados diretamente no `config.json`.

---

## Download (GitHub Releases / Actions)

1. Acesse a aba **[Releases](../../releases)** e baixe:
   - **`AulaSocdSwitcher-Setup.exe`** *(recomendado)* — instalador com 1 clique, atalhos, inicialização automática com o Windows e desinstalador oficial.
   - **`AulaSocdSwitcher.exe`** — versão portátil standalone (sem instalação).
2. Ao instalar e abrir, o app já fica pronto para controlar o SOCD manualmente e monitorar os processos configurados (minimizar envia direto para a bandeja).

---

## Comandos CLI (opcional)

```powershell
AulaSocdSwitcher.exe --minimized     # Inicia minimizado na bandeja (usado no boot do Windows)
AulaSocdSwitcher.exe --list          # Lista teclados suportados conectados
AulaSocdSwitcher.exe --status        # Mostra conexao, firmware e bateria
AulaSocdSwitcher.exe --cs2           # Aplica modo CS2 (SOCD OFF) agora
AulaSocdSwitcher.exe --normal        # Aplica modo Normal (SOCD ON) agora
AulaSocdSwitcher.exe --save-normal   # Salva snapshot atual como profiles\normal.json
AulaSocdSwitcher.exe --save-cs2      # Salva snapshot atual como profiles\cs2.json
```

---

## Compilação local

Requer apenas Windows 10/11 (usa `dotnet` SDK se disponível ou o `csc.exe` do .NET Framework 4.x já embutido no Windows):

```powershell
.\build.ps1
```

O executável será gerado em `dist\AulaSocdSwitcher.exe`.

## CI/CD (GitHub Actions)

O workflow [.github/workflows/build.yml](.github/workflows/build.yml):
- Compila `AulaSocdSwitcher.exe` em `windows-latest` a cada push/PR na `main`, executa smoke test (`--help`), gera `SHA256SUMS.txt` e disponibiliza o artifact.
- Ao publicar uma tag `v*` (ex.: `git tag v1.1.0 && git push origin v1.1.0`), cria automaticamente uma **GitHub Release** com o `.exe` e o checksum anexados.
