# 0007. Wszystko trafia do dziennika, a działania odwracalne mają osobny

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Użytkownik chce wiedzieć, co zrobił asystent, i móc to odwrócić.

## Decyzja
Każde działanie jest zapisywane. To, co da się cofnąć, trafia dodatkowo do osobnego dziennika cofania.

## Rozważane opcje
Jeden wspólny dziennik z danymi do cofnięcia, jak w pierwszym szkicu: zastąpiony.

## Skutki
Moduł musi umieć podać sposób cofnięcia swoich odwracalnych działań.
