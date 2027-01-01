# 0015. Architektura i plan etapu 1 przyjęte

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Po poprawkach dotyczących zgód, sieci i Dockera użytkownik ocenił, że całość wygląda dobrze.

## Decyzja
Przyjmujemy [architekturę](../architektura.md) i zadania etapu 1 z [planu](../plan.md):

- zostajemy przy .NET i obecnym repozytorium, z nowym rdzeniem;
- rdzeń działa w Dockerze, a moduły pulpitu w małym programie (węźle) w Windows;
- moduły są osobnymi procesami MCP;
- zgód pilnuje kod, według trzech poziomów ryzyka; działania masowe traktujemy jak nieodwracalne;
- zaczynamy od Qwen3.5 9B, a w zadaniu 1.7 porównujemy go z Bielikiem 11B v3.1 i Gemmą 4 12B.

## Rozważane opcje
- Python od zera: więcej bibliotek AI, ale trudniejsza integracja z Windows.
- Moduły jako biblioteki w jednym procesie: prościej, ale awaria jednego zatrzymuje całość.
- Zgody zapisane tylko w instrukcji dla modelu: nie dają żadnej gwarancji.
- Wszystko w Dockerze: niemożliwe, bo kontener nie otworzy programu na pulpicie. Wszystko w Windows: trudniej przenieść.
- Wybór modelu według rankingów: nie mierzą polskich poleceń.

## Skutki
Etapy od 2 wzwyż i rozwiązania dla nich pozostają propozycją i wymagają osobnych planów.
