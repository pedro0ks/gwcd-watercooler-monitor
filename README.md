# GWCD — Water Cooler Display + Hardware Monitor (CPU / GPU / RAM)

Versão modificada e ultra-leve (Native AOT) do controlador para telas USB de water cooler (`VID: 2A55`, `PID: 9990`, 480×480), adicionando **monitoramento de hardware em tempo real** e um **editor visual de arrastar e soltar** direto na interface.

*Modified lightweight Native AOT controller for USB water cooler displays (`2A55:9990`, 480×480), featuring real-time hardware monitoring and a visual drag-and-drop overlay editor.*

---

## ✨ Novidades desta versão / What's New
* **Monitoramento Nativo (Zero Bloatware):** Lê **CPU (%)**, **GPU (%)** e **RAM (%)** diretamente das APIs nativas do Windows (`kernel32` e `pdh.dll`), sem depender de programas pesados como MSI Afterburner ou AIDA64.
* **Editor Visual Drag-and-Drop:** Nova aba **Monitoramento** dentro do `GWCD.exe` com prévia circular 480×480 para arrastar CPU, GPU e RAM livremente com o mouse.
* **Personalização Completa:** Escolha fonte, tamanho, negrito, cor do texto, cor/opacidade da tarja de fundo e formato personalizado (`{v}`).
* **Estabilidade USB (`24bppRgb`):** Codificação otimizada de quadros e recuperação automática contra timeouts USB (erro 121).

---

## 🚀 Como Instalar e Usar / How to Install & Use

### 1. Instalar o Driver USB (apenas na primeira vez)
1. Baixe e abra o [Zadig](https://akeo.ie).
2. Vá no menu **Options > List All Devices**.
3. Selecione o dispositivo **`2A55 9990`** na lista.
4. Escolha **`WinUSB`** como driver de destino e clique em **Replace Driver** (ou *Install Driver*).

### 2. Executar o Programa
1. Baixe o arquivo **`GWCD-Monitor.zip`** na aba [**Releases**](https://github.com) deste repositório.
2. **Extraia todo o conteúdo** do `.zip` para uma pasta no seu PC (não execute de dentro do arquivo compactado).
3. Abra o **`GWCD.exe`**.
4. Adicione seu GIF ou imagem na biblioteca e clique no botão **Monitoramento** no topo da janela para ativar e posicionar os sensores na tela.

---

## 🛠️ Compilar do Código-Fonte / Build from Source
Requer **.NET 10 SDK** (Windows x64):

```powershell
dotnet publish Gwcd.slnx -c Release
```
