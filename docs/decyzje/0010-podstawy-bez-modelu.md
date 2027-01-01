# 0010. Podstawowe funkcje działają bez modelu

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Model może być niedostępny, np. gdy kartę zajmuje gra.

## Decyzja
Podstawowe polecenia i przypomnienia działają także wtedy, gdy model nie odpowiada.

## Rozważane opcje
Obsługa wszystkiego przez model: mniej kodu, ale bez karty nic by nie działało.

## Skutki
W etapie 1 dotyczy to cofania i przeglądu dziennika. Szybka ścieżka dla pozostałych poleceń dochodzi w etapie 2.
