# SetupHub

Aplicação para Windows x64 que reúne controle de ventoinhas, iluminação, processador, placa de vídeo, telas, energia e perfis.

## Instalador

- Download em [Releases](https://github.com/DreamerJP/SetupHub/releases): um arquivo só, com todas as ferramentas que o SetupHub usa.
- Requer permissão de administrador.
- `--automatico`: instalação ou atualização sem interação; encerra ao concluir e abre o SetupHub.

## Estrutura

- `src/`: código-fonte dos aplicativos, serviço e instalador.
- `src/kits/`: componentes usados na montagem do instalador.
- `gerar-instalador.sh`: gera o instalador na pasta do projeto; roda os testes de lógica antes e não gera com teste falhando nem com ferramenta faltando em `src/kits/`. Sem a pasta de testes, gera com aviso; sem o .NET do projeto em `.cache/ferramentas`, para e diz o que falta.
- `.cache/`: .NET da compilação e compilação; apagar não perde nada além do .NET, que é o SDK 10 x64 (usado: 10.0.402) da Microsoft, extraído em `.cache/ferramentas/dotnet10` com o `ambiente.sh` ao lado.

## Requisitos

- Windows x64.
- .NET SDK 10.
- Git Bash ou outro terminal Bash.