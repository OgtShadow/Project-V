# 0038. Plan symulowanego domu przyjęty

- Data: 2027-01-02
- Stan: przyjęta

## Kontekst
Decyzja [0036](0036-symulowany-dom.md) ustaliła, że etap 5 zaczyna się od symulowanego domu, ale nie mówiła, jak go zbudować.

## Decyzja
Użytkownik przyjął plan: [symulowany dom](../symulowany-dom.md), [moduł `home`](../umiejetnosci/home.md) i zadania 5.1–5.7 w [planie](../plan.md#etap-5-dom). Najważniejsze punkty:

- mieszkanie jest wymyślone: pięć pomieszczeń i 21 urządzeń;
- Home Assistant działa naprawdę, w kontenerze na tym samym komputerze, a urządzenia powstają z jego szablonów;
- V łączy się z nim przez REST i WebSocket, tokenem konta bez uprawnień administratora;
- kolejność etapów się nie zmienia: dom powstaje po etapach 3 i 4. Tego samego dnia użytkownik zlecił przygotowanie samego kontenera z symulowanym domem wcześniej, więc zadania 5.1 i 5.2 nie czekają na etap 5.

## Rozważane opcje
- Serwer MCP w Home Assistant: jego narzędzia nie mają naszych poziomów ryzyka i cofania, a dokumentacja opisuje logowanie przez OAuth.
- Zestaw pokazowy `demo`, dodatek hass-virtual i symulator przez MQTT: porównanie jest w [opisie domu](../symulowany-dom.md#jak-to-zbudować).

## Skutki
Dochodzą katalog `simulated-home/` i profil `home` w `docker-compose.yml`. Kontrakt modułu dostanie w polu `network` wpis `"setting:address"`, a rutyny znacznik „zawsze pytaj”. Dokumentacja Home Assistant nie obiecuje działania w Docker Desktop, ale próba na komputerze użytkownika 2027-01-02 wypadła dobrze, więc maszyna wirtualna nie jest potrzebna.
