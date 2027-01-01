# Moduły

Każdy moduł ma tu własny katalog: `<nazwa>/module.json`, `<nazwa>/src/` i `<nazwa>/tests/`.
Kontrakt opisuje rozdział „Moduły” w `docs/architektura.md`. Przykład użycia wszystkich możliwości leży w `tests/sample-modules/sample`.

## Nowy moduł

```powershell
powershell -ExecutionPolicy Bypass -File scripts/new-module.ps1 weather "Pogoda dla wybranej miejscowosci"
```

Skrypt tworzy moduł z `_template`, jego testy, dokument w `docs/umiejetnosci/` i zapytania Bruno, a projekty dopisuje do `ProjectV.sln`.
Moduł pulpitu wymaga dopisania `-RunsOn desktop`. Nowy moduł od razu przechodzi wspólne testy, a rdzeń sam go znajdzie.

## Cofanie i stałe zgody

- Narzędzie z polem `undo` zwraca `ToolResult.Undoable(tekst, argumenty)`. Argumenty trafiają do dziennika cofania i z nimi rdzeń wywoła narzędzie cofające.
- Narzędzie cofające najpierw sprawdza, czy stan się nie zmienił. Jeśli się zmienił, zwraca `ToolResult.Error` i niczego nie rusza.
- Pole `scope` wymienia argumenty, do których ogranicza się stała zgoda, np. `"scope": ["folder"]`. Bez niego zgoda obejmuje tylko wywołanie z identycznymi argumentami. Moduł sam sprawdza, czy reszta argumentów mieści się w tym zakresie.
