# 0025. Pasek tylko do pisania, kafelki o zmiennej szerokości

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Doprecyzowuje decyzję [0023](0023-szybki-pasek-i-kafelki.md) po obejrzeniu makiety.

## Decyzja
- Szybki pasek służy tylko do pisania. Kliknięcie w pasek go chowa, a kliknięcie w logo otwiera aplikację.
- Pasek nie ma stałej szerokości. Jego prawa strona stale rozmywa się w gwiezdny pył, a miejsca przybywa w miarę pisania.
- Pytanie o zgodę przychodzi jako powiadomienie i można odpowiedzieć na nie od razu w nim. Kliknięcie w powiadomienie otwiera aplikację.
- Kafelki w oknie można poszerzać i zwężać według upodobań użytkownika.
- Zgody i Moduły są częścią Ustawień, a nie osobnymi działami.

## Rozważane opcje
Pasek, który pokazuje też odpowiedzi, kroki i pytania o zgodę: wcześniejsza propozycja Claude'a, zastąpiona.

## Skutki
Przyciski powiadomienia obsługuje program V, a model nie ma do nich dostępu. **Propozycja:** odpowiedzi i postęp też przychodzą jako powiadomienia, gdy okno jest zamknięte, a powiadomienie nie przejmuje klawiatury, więc przypadkowy `Enter` niczego nie zatwierdzi. Sposób zmiany szerokości i zachowanie kliknięcia we wpisany tekst też są na razie propozycjami. Pasek wymaga przezroczystego okna, co trzeba sprawdzić w próbie technicznej. Szczegóły opisuje [interfejs](../interfejs.md).
