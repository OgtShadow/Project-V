# 0032. Front korzysta wyłącznie z tokenów

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Wygląd ma być spójny, bez przypadkowych wartości rozsianych po kodzie.

## Decyzja
- Wygląd całego interfejsu opierają tokeny, czyli nazwane wartości.
- Przed każdą zmianą frontu najpierw sprawdza się konwencję stylu projektu. Pilnuje tego skill `project-v-front`.

## Rozważane opcje
Wartości wpisywane wprost w komponentach: odrzucone.

## Skutki
Konwencję opisuje [styl](../styl.md). Użytkownik przyjął także nazwy tokenów, skale i automatyczny test, który odrzuca wartości wpisane poza plikiem tokenów.

## Uzupełnienie
2027-01-01: jeden wspólny kolor akcentu obejmuje zaznaczony dział, wiadomość użytkownika, przycisk wysyłania i pasek kontekstu. Tokenów ma być jak najmniej, więc nowy powstaje tylko wtedy, gdy żaden istniejący nie pasuje.
