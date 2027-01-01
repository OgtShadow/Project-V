# 0027. Kolejka poleceń, wygoda pisania i cisza w grze

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Uzupełnia decyzje [0023](0023-szybki-pasek-i-kafelki.md) i [0025](0025-pasek-tylko-do-pisania.md). Pasek pozwala wysłać następne polecenie, zanim V skończy poprzednie.

## Decyzja
Do etapu 2 wchodzą:

- kolejkowanie poleceń;
- szkic: pasek zachowuje niewysłany tekst;
- strzałka w górę przywołuje wcześniejsze polecenia;
- pasek podpowiada końcówkę, a `Tab` ją przyjmuje;
- podczas gry na pełnym ekranie przechodzą tylko pytania o zgodę.

## Rozważane opcje
Pasek, który wie, co zaznaczono, np. „przetłumacz to”: odłożony na czas po etapie 2, bo jest najdroższy.

## Skutki
Rdzeń musi przechowywać kolejkę. Jej szczegółowe zachowanie i osobne zadania w planie to na razie propozycje. Opisują je [interfejs](../interfejs.md) i [architektura](../architektura.md).
