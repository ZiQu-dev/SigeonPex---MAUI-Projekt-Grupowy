# SigeonPex

Gra w hasło w stylu Password Game z neal.fun, z dodatkowymi absurdalnymi regułami (brainrot), oraz Wordle, które zmienia słowo co 5 minut. Można grać samemu albo razem z drugą osobą w czasie rzeczywistym. Gra jest dla znajomych, którzy chcą wspólnie przejść przez reguły hasła i zgadnąć Wordle.

## Zespół

- Mateusz Korniak (MK, 180084)
- Mateusz Niemiec (MN, 177933)

## Jak to działa

Ekran główny ma trzy przyciski: **Solo**, **Multiplayer** i **Ustawienia**.

- **Solo** otwiera ekran gry w osobnym pokoju na serwerze. Solo też wymaga działającego API.
- **Multiplayer**: jedna osoba wybiera „Utwórz pokój”. Ekran pokazuje adres IP i kod pokoju.
  Druga osoba wpisuje adres IP i kod pokoju i wybiera „Dołącz”. Dołączający wchodzi do gry od razu.
  Host przechodzi do gry, gdy w pokoju są dwie osoby.
- **Ustawienia**: adres serwera i czyszczenie zapamiętanych wyników.

Ekran gry:

- status połączenia i czas gry,
- licznik do następnego słowa Wordle,
- wspólne Wordle z klawiaturą (6 prób),
- wspólne hasło z listą reguł, paskiem postępu i napisem „Najbliższy cel”,
- piaskownica do testowania hasła tylko u siebie; „Zastąp hasło wspólne” przenosi je do wspólnego hasła,
- przycisk z zębatką w pasku nagłówka otwiera Ustawienia.

Jeśli połączenie z pokojem zostanie zerwane, aplikacja pokazuje komunikat i wraca na ekran główny.

## Architektura

- **API w Go**: HTTP i WebSocket. Pokoje są w pamięci, więc restart serwera je czyści.
- **Aplikacja .NET MAUI**: Android, iOS, Mac Catalyst i Windows. Rozmawia z API przez HTTP i WebSocket.

Pełne opisy endpointów, komunikatów i reguł są w [api/api.md](api/api.md).

Mapa katalogów:

| Ścieżka | Zawartość |
|---|---|
| `main.go` | Start serwera i trasy HTTP (`/check`). |
| `rules.go` | Reguły hasła. |
| `wordle.go` | Słowo Wordle, rotacja co 5 minut, oznaczanie liter. |
| `rooms.go` | Pokoje i WebSocket. |
| `status.go` | `/status` i strona główna `/`. |
| `words5.txt` | Lista słów do zgadywania (wbudowana w program). |
| `*_test.go` | Testy API. |
| `api/api.md` | Dokumentacja API. |
| `docs/karta-zespolu.md` | Karta zespołu. |
| `ZASADY.md` | Zasady pracy z repozytorium. |
| `SigeonPex---MAUI-Projekt-Grupowy/` | Aplikacja MAUI. Strony: `HomePage`, `MultiplayerPage`, `MainPage` (ekran gry), `SettingsPage`. Katalogi: `Services/` (klient API, ustawienia), `ViewModels/`, `Platforms/` (kod dla każdej platformy). |

## Uruchomienie lokalne

**1. API (z katalogu głównego repozytorium):**

```bash
go run .
```

Serwer słucha na porcie 8080. Port zmienia zmienna `PORT`. Jeśli 8080 jest zajęte przez inny projekt, użyj np.:

```bash
PORT=8081 go run .
```

Sprawdzenie w przeglądarce: http://localhost:8080/ (albo na wybranym porcie).

**2. Aplikacja MAUI (z katalogu `SigeonPex---MAUI-Projekt-Grupowy/`):**

```bash
dotnet build -t:Run -f net11.0-maccatalyst
```

Można też uruchomić projekt z Rider.

**3. Adres serwera w aplikacji:** Ustawienia → Adres serwera.

- Domyślnie: `http://localhost:8080`. Działa, gdy aplikacja i API są na tym samym komputerze.
- Emulator Androida: `http://10.0.2.2:PORT`, gdzie `PORT` to port API.
- Telefon w tej samej sieci: `http://ADRES_IP_LAPTOPA:PORT`.

Przy dołączaniu do pokoju wpisz adres IP hosta. Jeśli API nie działa na porcie 8080, dopisz port, np. `192.168.1.10:8081`.

## Testy

Z katalogu głównego repozytorium:

```bash
go test ./...
```

## Znane ograniczenia

- Pokoje i wspólne hasło są tylko w pamięci. Restart serwera je czyści.
- Brak logowania i limitów zapytań. Kto zna kod pokoju, może zmienić jego hasło.
- Piaskownica (`POST /check`) nie ma limitu, więc przez wiele zapytań da się odgadnąć bieżące słowo Wordle.
- Lista słów pochodzi z systemowego słownika i zawiera rzadkie słowa, których nie ma w oficjalnym Wordle.
- Reguły są stylizowaną wersją gry, a nie wierną kopią neal.fun.

## Zasady pracy

Commity, autorstwo i push opisuje [ZASADY.md](ZASADY.md).
