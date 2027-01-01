# 0023. Szybki pasek i kafelkowe okno z jednym ciągłym czatem

- Data: 2027-01-01
- Stan: przyjęta, doprecyzowana przez [0025](0025-pasek-tylko-do-pisania.md)

## Kontekst
Zastępuje decyzję [0021](0021-okno-czatu.md). Głównym celem systemu jest rozmowa, a układ z listą osobnych rozmów szybko zapełniłby się drobnymi poleceniami.

## Decyzja
- Głównym sposobem pracy jest szybki pasek otwierany skrótem `Win + Alt + V`.
- Pełne okno jest kafelkowe: po lewej „Dzisiaj”, rutyny i ustawienia, a po prawej, na większej części, jeden ciągły czat.
- Czat obsługuje komendy i sam zarządza kontekstem.
- Gdy V wykonuje kroki, czat dzieli się w poziomie i pojawia się kafelek z ich podglądem.
- Tło reaguje na to, co robi V. W spoczynku gwiazdy prawie stoją, przy pracy płyną szybciej, a przy pytaniu o zgodę jedna wyraźnie pulsuje na mocny fiolet.

## Rozważane opcje
- Okno z listą osobnych rozmów, jak w Claude i Ollamie: zastąpione. Pozwalało oddzielić dłuższe tematy od drobiazgów.
- Skrót `Win + V`: pierwszy pomysł użytkownika, odrzucony, bo otwiera historię schowka Windows.
- Kolumna z podglądem kroków obok czatu: użytkownik wybrał podział w poziomie.

## Skutki
Lista rozmów znika, a dochodzą wyszukiwanie w historii i streszczanie kontekstu. Ciemny wygląd z decyzji [0020](0020-ciemny-wyglad.md) zostaje. Microsoft zastrzega skróty z klawiszem Windows dla systemu, więc trzeba sprawdzić skrót na docelowym komputerze. Szczegóły opisuje [interfejs](../interfejs.md).

## Uzupełnienie
2027-01-01, po obejrzeniu makiety: czat nie ma górnego paska z logo i opisem stanu, bo zabierał miejsce. Stan komputera jest w Ustawieniach, a nie w głównym widoku.

Przyjęty jest też podział: prawa strona to „teraz” (rozmowa, kroki, kolejka), a lewa to „przed” i „po” (rutyny, nadchodzące, ostatnio zrobione). Okno chowa `Esc` i zwykły przycisk zamykania Windows, a wyszukiwanie to komenda `/szukaj`.
