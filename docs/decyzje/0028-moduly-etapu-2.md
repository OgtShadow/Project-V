# 0028. Foldery, muzyka i pogoda w etapie 2

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Przed planowaniem modułów etapu 2 trzeba było ustalić ich zakres.

## Decyzja
- Moduł `files` może porządkować folder Pobrane i OneDrive.
- Moduł `media` obsługuje Spotify. Użytkownik nie używa innego programu do muzyki.
- Moduł `weather` wchodzi do etapu 2.

## Rozważane opcje
Na start tylko Pobrane: rekomendowane przez Claude'a, użytkownik dodał OneDrive.

## Skutki
Zmiany w OneDrive synchronizują się z chmurą i innymi urządzeniami. W OneDrive leżą też repozytoria z kodem. **Propozycja:** V pomija każdy folder, który zawiera `.git`, razem z całą zawartością. Czeka ona na odpowiedź użytkownika (M2 w [pytaniach](../pytania.md)).
