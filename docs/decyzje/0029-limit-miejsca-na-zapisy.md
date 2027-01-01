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
Ustawienia potrzebują pola z limitem i informacji, ile miejsca zajęto. Dzienniki nie usuwają się same, więc ich rozmiar musi być widoczny. Szczegóły opisuje [architektura](../architektura.md#przechowywanie).
