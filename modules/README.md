# Moduły

Każdy moduł ma tu własny katalog: `<nazwa>/module.json`, `<nazwa>/src/` i `<nazwa>/tests/`.
Kontrakt opisuje rozdział „Moduły” w `docs/architektura.md`. Działający wzór leży w `tests/sample-modules/sample`.

## Cofanie i stałe zgody

- Narzędzie z polem `undo` zwraca `ToolResult.Undoable(tekst, argumenty)`. Argumenty trafiają do dziennika cofania i z nimi rdzeń wywoła narzędzie cofające.
- Narzędzie cofające najpierw sprawdza, czy stan się nie zmienił. Jeśli się zmienił, zwraca `ToolResult.Error` i niczego nie rusza.
- Pole `scope` wymienia argumenty, do których ogranicza się stała zgoda, np. `"scope": ["folder"]`. Bez niego zgoda obejmuje tylko wywołanie z identycznymi argumentami. Moduł sam sprawdza, czy reszta argumentów mieści się w tym zakresie.
