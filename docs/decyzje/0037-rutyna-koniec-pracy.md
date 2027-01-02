# 0037. Rutyna „koniec pracy”

- Data: 2027-01-02
- Stan: przyjęta

## Kontekst
Decyzja [0030](0030-tryb-pracy-i-gry.md) opisuje tryb pracy i tryb gry, które niczego nie zamykają. Brakowało zakończenia pracy.

## Decyzja
Na razie rutyna „koniec pracy” zamyka tylko VS Code. Użytkownik może ją później zmienić.

## Rozważane opcje
Zamykanie także Dockera: rdzeń V działa w Dockerze, więc V wyłączyłby sam siebie.

## Skutki
Tryby z decyzji 0030 się nie zmieniają. VS Code trzeba zamknąć zwykłym poleceniem zamknięcia okna, aby mógł zapytać o niezapisane zmiany.
