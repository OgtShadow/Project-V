# 0029. Limit miejsca na zapisy

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Ciągła rozmowa i dzienniki rosną bez końca. Trzeba było ustalić, kiedy je usuwać.

## Decyzja
W ustawieniach jest limit miejsca, które mogą zająć zapisy. Po jego osiągnięciu V zaczyna je usuwać.

## Rozważane opcje
- Usuwanie po 30 dniach: wcześniejsza propozycja, odrzucona.
- Przechowywanie, dopóki użytkownik sam nie usunie: rekomendowane przez Claude'a, nie zostało wybrane.

## Skutki
Ustawienia potrzebują pola z limitem i informacji, ile miejsca zajęto. Co dokładnie wlicza się do limitu, w jakiej kolejności znika i jaka jest wartość początkowa, to na razie propozycja w [architekturze](../architektura.md#przechowywanie).
