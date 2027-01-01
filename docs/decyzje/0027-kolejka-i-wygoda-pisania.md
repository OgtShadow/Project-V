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
Rdzeń musi przechowywać kolejkę. W planie są to zadania 2.8 i 2.9. Szczegóły opisują [interfejs](../interfejs.md) i [architektura](../architektura.md).

## Uzupełnienie
2027-01-01, użytkownik przyjął zasady kolejki:

- Zadania idą po jednym, a krótkie polecenia wykonują się od razu, poza kolejką.
- V pyta o zgodę już przy dodawaniu zadania, a ponownie przed startem tylko wtedy, gdy plan się zmienił. Dzięki temu kolejka nie utknie, gdy użytkownik odejdzie od komputera. Uzupełnia to decyzję [0012](0012-stale-zgody.md).
- Odmowa pomija tylko to jedno zadanie, a „Zatrzymaj” przerywa bieżące i wstrzymuje resztę.
- Zadanie, które wciąż czeka na odpowiedź, przepuszcza następne. Przy każdym widać, czy zgoda już jest.
- Po restarcie kolejka czeka na wznowienie.
- Kroki i kolejka to dwa osobne kafelki nad czatem.
