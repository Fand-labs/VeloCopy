# Segurança

Se você encontrou uma vulnerabilidade no VeloCopy, **não abra uma issue pública**.
Use **Security → Report a vulnerability** (aviso privado) no repositório do GitHub.

Áreas sensíveis deste projeto, onde o cuidado é maior:

- **Sobrescrita/remoção de arquivos**: o motor copia, sobrescreve e move (apagando a origem)
- **Caminhos longos e unicode** (`\\?\`, nomes fora do padrão)
- **Menu de contexto / registro do Windows**: comandos executados a partir do Explorer
- **Executáveis de terceiros**: o `wget`, `nano`, `exiftool` e `platform-tools` embutidos vêm de projetos externos

Versões suportadas: apenas a mais recente publicada em Releases.
