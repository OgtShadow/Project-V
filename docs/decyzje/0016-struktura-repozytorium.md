# 0016. Struktura repozytorium

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Układ ma być czytelny i prosty do pracy.

## Decyzja
Przyjmujemy układ z [rozdziału 9 architektury](../architektura.md): rdzeń w `src/`, każdy moduł w `modules/<nazwa>/`, dokumentacja w `docs/`. Projektu nie umieszczamy w katalogu `.claude`.

## Rozważane opcje
Osobne repozytorium dla każdego modułu nie było omawiane.

## Skutki
Obecny kod zmienia położenie w ramach zadania 1.1 i kolejnych.
