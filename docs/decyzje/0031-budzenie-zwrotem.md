# 0031. Budzenie zwrotem do V, potem nasłuch polecenia

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Trzeba było ustalić, jak V ma reagować na głos w etapie 4.

## Decyzja
Próbujemy budzić V zwrotem w jego kierunku: „hej V”, „cześć V”, „ej V”, a może też samo „V”. Po zwrocie V zaczyna nasłuchiwać i rusza do pracy dopiero wtedy, gdy rozpozna polecenie. „V” wymawia się „wi”.

## Rozważane opcje
Osobne, dłuższe słowo wybudzające: wraca, jeśli próba zwrotów się nie uda.

## Skutki
Przed etapem 4 potrzebna jest próba na głosie użytkownika. Samo „V” jest ryzykowne. Sposób wykrywania opisuje [architektura](../architektura.md#słowo-wybudzające).
