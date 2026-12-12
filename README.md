# Cat Danty - Gato Reativo para OBS/Stream

![Cat Danty](https://img.shields.io/badge/OBS-Compatible-blue)
![C#](https://img.shields.io/badge/C%23-WinForms-purple)

Gato animado que reage ao teclado, mouse e microfone para usar em lives/streams no OBS.

## 🎮 Funcionalidades

- ✅ Animações de idle (parado), piscada e movimento de orelha
- ✅ Reage ao pressionar teclas (W, A, S, D, Space, Shift, Ctrl, Q, E, R, F, 1-5)
- ✅ Reage ao movimento do mouse (corpo se move)
- ✅ Reage ao clique do mouse (patas se movem)
- ✅ Boca se move conforme nível do microfone
- ✅ Servidor HTTP integrado para OBS Browser Source
- ✅ WebSocket para comunicação em tempo real
- ✅ Transparência alfa (sem chroma key)

## 📦 Requisitos

- Windows 10/11
- .NET Framework 4.0 ou superior
- OBS Studio (para usar na live)
- Microfone (opcional, para animação da boca)

## 🚀 Como Usar

### Método 1: Executável (Mais fácil)

1. Execute `CatDanty.exe`
2. O gato aparece na tela reagindo aos seus inputs
3. Configure no arquivo `config.txt` se necessário

### Método 2: OBS Browser Source (Recomendado para streams)

1. Execute `CatDanty.exe` (inicia servidor automaticamente)
2. No OBS:
   - Adicione **Navegador** (Browser Source)
   - URL: `http://localhost:8787/cat.html`
   - Largura: 800
   - Altura: 400
   - FPS: 24
3. O gato aparece dentro do OBS reagindo em tempo real!

### Método 3: OBS Window Capture

1. Execute `CatDanty.exe`
2. No OBS:
   - Adicione **Captura de Janela** (Window Capture)
   - Selecione: `[CatDanty.exe]: Cat Danty`
3. Pronto!

## ⚙️ Configuração

Edite `config.txt`:

```ini
pasta=assets              # Pasta dos sprites
fps=24                    # Frames por segundo
escala=1                  # Tamanho (0.5 = metade, 2 = dobro)
sempre_no_topo=true       # Janela sempre visível
travado=false             # Se true, cliques passam através da janela
janela_visivel=true       # Mostra janela na tela
servidor_obs=true         # Ativa servidor HTTP para OBS
porta=8787                # Porta do servidor HTTP
mouse_sensibilidade=3     # Sensibilidade movimento mouse
mic_ligado=true           # Ativa animação da boca por microfone
mic_dispositivo=-1        # -1 = microfone padrão
mic_ganho=1.4             # Amplifica sinal do microfone
x=40                      # Posição X inicial
y=40                      # Posição Y inicial
```

## 🎨 Sprites

A pasta `assets/` contém:

- `frames/` - Animações principais (idle, blink, ear_twitch, key_press, mouse_move, click)
- `teclas/camadas/` - Sprites das teclas que acendem ao pressionar
- `recortes/boca/` - Estados da boca (closed, small, medium, wide)

Todos os sprites são PNG com transparência.

## 🔧 Compilar do Código

```bash
# No PowerShell ou CMD
cd "e:\cs\Counter Strike\Cat Danty\CatDanty"
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /out:CatDanty.exe /optimize+ CatDanty.cs
```

## 📡 API do Servidor

Quando `servidor_obs=true`, o gato roda um servidor HTTP local:

- `http://localhost:8787/cat.html` - Página HTML5 do gato
- `http://localhost:8787/api/assets` - JSON com metadados dos sprites
- `http://localhost:8787/api/state` - Estado atual (teclas pressionadas, nível mic, etc)
- `ws://localhost:8788/` - WebSocket para updates em tempo real

## 🎯 Uso em Streams

### OBS Studio

1. **Browser Source** (Melhor performance):
   ```
   URL: http://localhost:8787/cat.html
   Largura: 800
   Altura: 400
   FPS personalizado: 24
   ```

2. **Window Capture** (Mais simples):
   - Capture a janela `[CatDanty.exe]: Cat Danty`
   - Redimensione conforme necessário

### Posicionamento Sugerido

- **Gameplay**: Canto inferior direito/esquerdo (escala 0.6)
- **Chatting**: Centro inferior (escala 0.8)
- **Intermissão**: Qualquer lugar (escala 1.0)

## 🐛 Problemas Conhecidos

- **Gato não aparece no OBS Window Capture**: Execute o OBS como Administrador
- **Servidor não inicia**: Verifique se porta 8787 está livre
- **Microfone não funciona**: Ajuste `mic_ganho` ou `mic_dispositivo` no config

## 📝 Licença

Projeto open source. Sprites baseados em Smudge Gamer Sprites V2.

## 👤 Autor

**Danty**
- Email: danty.aburai@gmail.com
- GitHub: [@Danty-Cod](https://github.com/Danty-Cod)

## 🙏 Créditos

- Sprites: Smudge Cat / Bongo Cat community
- Inspirado em: Bongo Cat for Desktop

---

⭐ Se você gostou, dê uma estrela no repositório!
