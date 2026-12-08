# AULA HE SOCD & Profile Switcher

Utilitário nativo para Windows (~42 KB, zero dependências) que detecta automaticamente quando **Counter-Strike 2 (`cs2.exe`)** abre ou fecha e alterna o **SOCD** (e opcionalmente o **perfil completo com LED/cor por tecla e Game Mode**) diretamente na memória do teclado via protocolo oficial **HID (`0xAA`/`0x55`)** — funcionando tanto no **dongle 2.4GHz** quanto no **cabo USB**, sem precisar abrir o navegador.

> **Segurança / Anti-Cheat:** o executável apenas envia o mesmo pacote oficial de configuração HID do AULA HUB diretamente ao teclado quando o processo do jogo inicia ou fecha. Ele **não** intercepta teclas, **não** injeta inputs no Windows e **não** lê/escreve memória do jogo.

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

## Download do `.exe` (GitHub Actions / Releases)

1. Baixe `AulaSocdSwitcher.exe` na aba **[Releases](../../releases)** (ou nos *Artifacts* da aba **Actions**).
2. Coloque o executável em uma pasta fixa (ex.: `C:\Tools\AulaSocdSwitcher\AulaSocdSwitcher.exe`) e dê duplo clique.
3. Um ícone circular aparecerá na bandeja do sistema (perto do relógio). Clique com o botão direito para:
   - Ativar **"Iniciar com o Windows"** (1 clique, sem precisar de Admin).
   - Salvar snapshots completos de perfil (**Normal / SOCD ON** e **CS2 / SOCD OFF**, incluindo cores LED por tecla).
   - Alternar manualmente, consultar a bateria ou abrir o `watcher.log`.

---

## Como funciona

### Modo 1 — Automático (zero configuração)
Basta rodar `AulaSocdSwitcher.exe` com o SOCD ativado no teclado:
- Na primeira troca, ele detecta automaticamente todas as teclas configuradas com **SOCD** (`pageType = 0x0B`), salva um backup em `keymatrix-backup.bin`, desliga o SOCD quando `cs2.exe` abre e religa quando `cs2.exe` fecha.

### Modo 2 — Perfis completos (SOCD + cor de LED para identificação visual)
Se você quiser também mudar a cor dos LEDs (por exemplo, um detalhe vermelho quando SOCD está ON e verde quando está OFF):
1. Deixe o teclado no seu **perfil Normal (SOCD ON)** e clique com o botão direito no ícone da bandeja -> **Salvar perfil atual como Normal (SOCD ON)** (`profiles\normal.json`).
2. Troque para o seu **perfil do CS2 (SOCD OFF + outra cor)** no AULA HUB, feche a aba do site e clique -> **Salvar perfil atual como CS2 (SOCD OFF)** (`profiles\cs2.json`).
3. A partir daí, o aplicativo compara os dois arquivos e envia **apenas os blocos que mudam** (teclas/SOCD + LED/cor por tecla + Game Mode) sempre que `cs2.exe` abrir ou fechar.

---

## Comandos CLI (opcional)

```powershell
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
- Ao publicar uma tag `v*` (ex.: `git tag v1.0.0 && git push origin v1.0.0`), cria automaticamente uma **GitHub Release** com o `.exe` e o checksum anexados.
