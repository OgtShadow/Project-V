# 0029. Limit miejsca na zapisy

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Ciągła rozmowa i dzienniki rosną bez końca. Trzeba było ustalić, kiedy je usuwać.

## Decyzja
W ustawieniach jest limit miejsca, które mogą zająć zapisy. Po jego osiągnięciu V zaczyna usuwać czaty. Na start limit wynosi 1 GB.

Automatycznie mogą zniknąć tylko czaty. Zgody, pamięć, rutyny i pozostałe dane usuwa wyłącznie użytkownik.

## Rozważane opcje
- Usuwanie po 30 dniach: wcześniejsza propozycja, odrzucona.
- Przechowywanie, dopóki użytkownik sam nie usunie: rekomendowane przez Claude'a, nie zostało wybrane.

## Skutki
Najstarsze czaty znikają po cichu. Ostrzeżenie przed limitem użytkownik odrzucił, bo tak stare wiadomości i tak nie są w kontekście rozmowy. Ustawienia pokazują limit i zajęte miejsce. Szczegóły opisuje [architektura](../architektura.md#przechowywanie).
