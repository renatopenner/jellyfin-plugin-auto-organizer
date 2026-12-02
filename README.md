# Jellyfin Auto Organizer Plugin

Plugin oficial para **Jellyfin Server (12.4+)** que roda diretamente dentro do servidor (Linux, Docker ou Windows) para manter seu catálogo limpo e organizado automaticamente.

## Funcionalidades

- **Exclusão automática de vídeos de propaganda**: detecta e remove clipes promocionais de torrents (`BLUDV.mp4`, `WOLVERDON*.mp4`, `COMANDO*.mp4`, etc.) respeitando um limite máximo de duração configurável (padrão: 5 minutos).
- **Roteamento de Séries (mesmo HD)**: identifica episódios (`SxxExx`) que caíram na pasta de `torrents` / Filmes e move os arquivos de vídeo e legendas diretamente para `<TvLibraryRootPath>/<Série>/Season <XX>/`, removendo arquivos `movie.nfo` antigos.
- **Atualização automática de metadados e capas**: dispara atualização de metadados e imagens para itens sem sinopse ou sem pôster.
- **Tarefa Agendada nativa**: aparece em **Painel -> Tarefas Agendadas** como `Auto Organizer` e pode ser configurada em **Painel -> Plugins -> Auto Organizer**.

## Instalação no Jellyfin (1 clique via Repositório)

1. No Jellyfin, abra **Painel (Dashboard) -> Plugins -> Repositórios**.
2. Clique em **+** e adicione a URL:
   ```text
   https://raw.githubusercontent.com/renatopenner/jellyfin-plugin-auto-organizer/main/manifest.json
   ```
3. Vá em **Catálogo**, procure por **Auto Organizer** e clique em **Instalar**.
4. Reinicie o servidor Jellyfin.

## Instalação Manual (GitHub Releases)

1. Baixe o arquivo `.zip` mais recente na aba **Releases** deste repositório.
2. Extraia a pasta em `<config>/plugins/AutoOrganizer/` no seu servidor Jellyfin.
3. Reinicie o Jellyfin.
