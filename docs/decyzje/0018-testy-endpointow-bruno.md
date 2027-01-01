# 0018. Endpointy testujemy w Bruno

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Testy endpointów mają być łatwe w obsłudze i leżeć w repozytorium.

## Decyzja
Testy endpointów robimy w Bruno, a kolekcję trzymamy w repozytorium.

## Rozważane opcje
Nie omawiano innych opcji.

## Skutki
Rdzeń udostępnia endpointy HTTP, tylko lokalnie i za tokenem. Kolekcja leży w `tests/bruno/`, a tokeny poza repozytorium. Testy jednostkowe i kontraktowe zostają w kodzie. Szczegóły opisuje [architektura](../architektura.md).
