# Skille projektu

Każdy skill to osobny folder z plikiem `SKILL.md`. Claude Code wczytuje je sam po otwarciu tego repozytorium.

| Skill | Kiedy używać |
|---|---|
| [project-v-praca](project-v-praca/SKILL.md) | na początku każdego zadania: najpierw plan, potem osobna gałąź, testy i dokumentacja |
| [project-v-modul](project-v-modul/SKILL.md) | przy tworzeniu, zmianie i przeglądzie modułu asystenta |
| [project-v-front](project-v-front/SKILL.md) | przed każdą zmianą frontu: najpierw konwencja stylu i tokeny |
| [project-v-dokumentacja](project-v-dokumentacja/SKILL.md) | po każdym ustaleniu i przed nowym etapem prac |

## Nowy skill

1. Utwórz folder `project-v-nazwa`, małymi literami i z myślnikami.
2. Dodaj w nim `SKILL.md` z nagłówkiem `name` i `description`. Opis mówi, kiedy skilla użyć, bo na jego podstawie Claude go wybiera.
3. Dopisz wiersz do tabeli powyżej.

Nie wpisuj tu haseł, tokenów ani prywatnych danych, bo repozytorium jest publiczne.

To skille dla Claude Code, który pomaga budować projekt. Moduły samego asystenta mają osobny folder, opisany w `docs/architektura.md`.
