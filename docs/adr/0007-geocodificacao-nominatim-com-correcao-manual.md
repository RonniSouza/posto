# ADR 0007 — Geocodificação com Nominatim e correção manual

- Status: aceito
- Data: 2026-12-04

## Contexto
A ANP não publica coordenadas, e a busca por raio (função central do site) depende delas.
Testamos o Nominatim (OpenStreetMap) com os 47 postos de Recife/Olinda em 04/12/2026:

| Resultado | Postos |
|---|---|
| Achou o número do endereço | 24 |
| Achou só a rua (o ponto pode ficar a quilômetros do posto em avenidas longas) | 18 |
| Não achou | 5 |

Expandir as abreviações da ANP (`PRES`, `GOV`, `ENG`...) e corrigir erros de grafia (`GOVERNARDOR`)
recuperou 3 dos não encontrados, mas só no nível da rua. O limite é o próprio OSM, que não tem a numeração
da maioria das avenidas da região. A Google Geocoding API provavelmente seria mais precisa, mas exige uma conta
com cartão e uma chave de API, o que pesa num projeto de portfólio que roda só localmente.

## Decisão
- **Nominatim** como geocodificador, respeitando a política de uso: no máximo 1 consulta por segundo
  (limitador singleton) e um User-Agent que identifique a aplicação.
- **Correções manuais** num arquivo versionado (`src/Posto.Worker/correcoes-localizacao.json`, por CNPJ),
  com prioridade sobre o Nominatim. É assim que os postos imprecisos ganham coordenadas confiáveis.
- **Precisão gravada com o ponto** (`PrecisaoLocalizacao`: `Numero`, `Rua`, `Manual`), para a API e o front
  poderem avisar quando a localização é aproximada.
- **Resultado fora do município pedido é descartado** (o OSM às vezes devolve uma rua homônima de outra cidade).
- **Cada endereço é consultado uma vez**: a data da tentativa fica no posto (`GeocodificacaoTentadaEm`).
  Endereço não encontrado só volta a ser consultado depois de 30 dias (`Importacao:RetentarGeocodificacaoApos`);
  postos localizados pela rua não são reconsultados, porque o Nominatim daria a mesma resposta.
- **Mudança de endereço invalida a localização**, inclusive a manual: o posto volta para a fila.
- O Worker geocodifica logo depois de cada importação, mesmo se a importação falhar.

## Consequências
Precisão boa para cerca de metade dos postos sem nenhum custo; o resto depende de correção manual, que
precisa ser repetida para cada posto novo ou que mude de endereço. Se a cobertura de postos crescer (outras
cidades) e a correção manual deixar de ser viável, a troca por outro provedor fica isolada na implementação de
`IGeocodificador` (Infrastructure), sem mudar Domain nem Application.
