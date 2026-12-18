# Karta zespołu

## Skład

- Mateusz Korniak (developer@mateuszkorniak.pl)
- Mateusz Niemiec (luminal.mn@gmail.com)

## Projekt

Gra w hasło w stylu neal.fun z dodatkowymi regułami, Wordle rotującym co 5 minut i trybem współpracy dla dwóch osób.

## API

Backend w Go. Szczegóły w [api/api.md](../api/api.md).

| Metoda | Ścieżka | Do czego |
|---|---|---|
| GET | `/` | Strona w przeglądarce ze statusem (4 pola) |
| GET | `/status` | Ten sam status w JSON |
| POST | `/check` | Sprawdzenie hasła (piaskownica) |
| GET | `/rooms/{kod}/ws` | WebSocket pokoju: wspólne hasło i Wordle na żywo |

## Dla kogo

Dla znajomych, którzy chcą wspólnie przejść przez absurdalne reguły hasła i zgadnąć Wordle w jednym pokoju.

## Plan dwóch stron

**Strona 1: Połączenie i Wordle.** Adres serwera, kod pokoju, plansza Wordle z klawiaturą, licznik do nowego słowa
i pokazywanie, kiedy ktoś pisze.

**Strona 2: Hasło wspólne i piaskownica.** Wspólne hasło edytowane na żywo, lista reguł z wynikiem, osobna
piaskownica do testów i przycisk „Zastąp hasło wspólne”.

Stan: aplikacja ma cztery ekrany. Start (Solo, Multiplayer, Ustawienia), Multiplayer (utworzenie pokoju albo dołączenie
kodem i adresem IP), Ustawienia (adres serwera) i ekran gry. Ekran gry ma status połączenia, Wordle, wspólne hasło,
pasek postępu, najbliższy cel i piaskownicę na jednej stronie, bez podziału na dwie strony z planu. Adres serwera
i kod pokoju nie są już na ekranie gry, tylko w Ustawieniach i na ekranie Multiplayer.

## Zatwierdzenie

- Skład: do uzupełnienia po zatwierdzeniu przy stoliku.
- Plan dwóch stron: do zatwierdzenia przy stoliku.
