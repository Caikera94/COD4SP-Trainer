# COD4SP Trainer

Trainer para o **singleplayer** do *Call of Duty 4: Modern Warfare* (PC, `iw3sp.exe`).
Janela pequena que fica por cima do jogo, com teclas de atalho e um bip ao ligar/desligar cada opção.

> ⚠️ Use **somente no singleplayer**. Alterar a memória do jogo no multiplayer pode resultar em ban (PunkBuster/VAC).

## Download

Baixe o `COD4SP_Trainer.exe` pronto na página de **[Releases](../../releases/latest)**.
Não precisa instalar nada além do .NET Framework 4, que já vem no Windows 10/11.

## Como usar

1. Abra o Call of Duty 4 e entre numa missão.
2. Abra o `COD4SP_Trainer.exe`. Em alguns segundos ele mostra *"Conectado ao iw3sp.exe (18/18 dvars)"*.
3. Ligue/desligue as opções pelas teclas abaixo (funcionam com o jogo em foco) ou clicando na janela.

| Tecla | Opção | O que faz |
|---|---|---|
| F5 | Vida infinita | Zera o dano recebido (tiro, explosão, corpo a corpo) e o dano de queda |
| F6 | Munição infinita | O pente não diminui ao atirar (`player_sustainAmmo`) |
| F7 | Sprint infinito | Corrida sem cansar |
| F8 | Sem tranco ao levar tiro | Remove o "chute" da câmera quando você é atingido (não remove o recuo da arma ao atirar) |
| F9 | Super pulo | Pulo cerca de 3,5× mais alto |
| F10 | Fôlego infinito | Segura a respiração na mira de sniper sem limite |
| F11 | Corpo a corpo com alcance maior | Alcance da faca ~3× maior |

Ao desligar uma opção (ou fechar o trainer), os valores originais do jogo são restaurados.

Se aparecer *"Falha ao abrir processo"*, execute o trainer como administrador.

## Como funciona

O trainer não usa endereços fixos. Ele lê a memória do `iw3sp.exe` e localiza as variáveis internas do
motor do jogo (*dvars*) **pelo nome** — por exemplo `player_damageMultiplier`, `player_sustainAmmo`,
`jump_height` — e reescreve os valores a cada 100 ms (os scripts de dificuldade do jogo tentam
restaurá-los). Por isso continua funcionando mesmo se o executável do jogo for de outra versão.
A cada 3 segundos ele também procura de novo as variáveis que ainda não encontrou (algumas versões só as
criam ao carregar uma missão).

## Compilar a partir do código

Não precisa de Visual Studio: o compilador C# já vem com o Windows.

```bat
build.cmd
```

Isso gera o `COD4SP_Trainer.exe` (32 bits) com o ícone `mw.ico`, usando
`C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe`.

## Licença

Código distribuído sob a licença [MIT](LICENSE).

## Aviso

Projeto não oficial, sem relação com a Activision ou a Infinity Ward. *Call of Duty* é marca registrada
da Activision Publishing, Inc.
