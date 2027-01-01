# 0030. Zawartość trybu pracy i trybu gry

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Oba tryby powstają w etapie 3, a ich zawartość była otwarta.

## Decyzja
Na razie:

- tryb pracy otwiera Dockera, VS Code, Spotify i Claude;
- tryb gry uruchamia podaną grę, Spotify i Discorda.

## Rozważane opcje
Zamykanie programów przy zmianie trybu: użytkownik nie wskazał żadnego, więc tryby na razie niczego nie zamykają.

## Skutki
Rdzeń V działa w Dockerze, więc musi on być uruchomiony już wcześniej. Tryb pracy otworzy więc okno Docker Desktop, a tryb gry nie może Dockera zamknąć, bo wyłączyłby V. Bez nazwy gry V musi o nią zapytać.
