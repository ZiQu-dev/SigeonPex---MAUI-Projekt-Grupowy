# API gry w hasło

API naśladuje reguły gry Password Game z neal.fun, z dodatkowymi regułami i Wordle, które rotuje co 5 minut.
Pokój pozwala dwóm osobom wspólnie pisać hasło i zgadywać Wordle na żywo przez WebSocket.

Serwer nasłuchuje na porcie `8080` (zmienna `PORT` go zmienia). Wszystkie odpowiedzi JSON mają klucze po angielsku,
a teksty (reguły, komunikaty, błędy) są po polsku.

## Przegląd

| Metoda | Ścieżka | Opis |
|---|---|---|
| GET | `/` | Strona HTML ze statusem serwera (4 pola) |
| GET | `/status` | Ten sam status w JSON |
| POST | `/check` | Sprawdza hasło względem reguł |
| GET | `/rooms/{kod}/ws` | WebSocket pokoju: wspólne hasło i Wordle na żywo |

## Status

### `GET /status`

```json
{
  "rules": 46,
  "rooms": 2,
  "seconds_left": 141,
  "guess_words": 8506
}
```

| Pole | Opis |
|---|---|
| `rules` | Liczba reguł hasła. |
| `rooms` | Liczba pokojów utworzonych od startu serwera. |
| `seconds_left` | Sekundy do rotacji słowa Wordle. |
| `guess_words` | Liczba słów dozwolonych do zgadywania. |

`GET /` pokazuje te same cztery pola w tabeli.

## Sprawdzanie hasła

### `POST /check`

```http
POST /check
Content-Type: application/json

{"password": "twoje hasło"}
```

**Odpowiedź `200 OK`**

```json
{
  "valid": false,
  "rules": [
    {"text": "Hasło musi mieć co najmniej 5 znaków.", "passed": true},
    {"text": "Hasło musi zawierać cyfrę.", "passed": false}
  ]
}
```

Reguły są sprawdzane po kolei i lista kończy się na **pierwszej niespełnionej**. `valid` jest `true` tylko wtedy,
gdy wszystkie reguły są spełnione. Hasło nie jest odsyłane z powrotem.

| Status | Kiedy |
|---|---|
| 400 | Treść nie jest poprawnym JSON-em albo ma inny kształt. Dotyczy też treści powyżej 4096 bajtów. |
| 404 | Nieznana ścieżka. |
| 405 | Zła metoda dla znanej ścieżki. |

## Pokój (WebSocket)

`GET /rooms/{kod}/ws` przechodzi w WebSocket. `{kod}` ma 1–32 znaki: `a–z`, `0–9` albo `-`. Inny kod daje `400`
przed połączeniem. Pokój powstaje przy pierwszym wejściu i działa w pamięci, więc restart serwera go kasuje.

Po połączeniu serwer wysyła aktualny stan (`state`).

### Wiadomości od klienta

Każda wiadomość to JSON z polami `type` i `text`. Maks. 4096 bajtów; większa wiadomość zamyka połączenie.

| `type` | `text` | Efekt |
|---|---|---|
| `password` | nowe hasło główne | Zapisuje hasło w pokoju. Pozostali dostają `password`, nadawca dostaje `check`. |
| `draft` | szkic słowa Wordle | Zapisuje szkic. Pozostali dostają `draft`. Szkic jest oczyszczany do liter `a–z`, maks. 5. |
| `guess` | (pomijane) | Zgaduje szkic jako słowo. Wszyscy dostają `state`, a nadawca przy błędzie `error`. |
| `typing` | `password` albo `draft` | Sygnał „ktoś pisze”. Pozostali dostają `typing` z tym samym `text`. |
| `sync` | (pomijane) | Odsyła nadawcy aktualny `state`. Używane przez „pociągnij, aby odświeżyć”. |

Przykład:

```json
{"type": "password", "text": "Marzec 997!"}
```

### Wiadomości od serwera

| `type` | Do kogo | Zawartość |
|---|---|---|
| `state` | wszyscy (po `guess`, rotacji i przy połączeniu) | `password`, `check` i `wordle` |
| `password` | pozostali w pokoju | `password` i `check` |
| `check` | nadawca `password` | `check` (wynik reguł dla jego hasła) |
| `draft` | pozostali w pokoju | `text` z oczyszczonym szkicem |
| `typing` | pozostali w pokoju | `text`: `password` albo `draft` |
| `error` | nadawca `guess` | `text` z komunikatem po polsku |
| `presence` | wszyscy w pokoju | `count`: liczba graczy w pokoju (po dołączeniu i wyjściu) |

Obiekt `check` ma taki sam kształt jak w `POST /check`. Obiekt `wordle`:

```json
{
  "seconds_left": 212,
  "max_attempts": 6,
  "guesses": [
    {"word": "crane", "marks": ["absent", "present", "correct", "absent", "absent"]}
  ],
  "draft": "la",
  "solved": false,
  "failed": false
}
```

| Pole | Opis |
|---|---|
| `seconds_left` | Sekundy do rotacji słowa. |
| `max_attempts` | Maksymalna liczba prób (6). |
| `guesses` | Zgadywane słowa w kolejności i oznaczenia liter: `correct`, `present`, `absent`. |
| `draft` | Szkic aktualnej próby, wspólny dla pokoju. |
| `solved` | `true`, gdy ktoś z pokoju odgadł słowo. |
| `failed` | `true`, gdy skończyły się próby. |
| `answer` | Słowo. Pojawia się tylko po `solved` albo `failed`. |

Oznaczenia liter działają jak w Wordle: podwójne litery dostają podpowiedź tyle razy, ile występują w słowie.

### Słowo Wordle

- Słowo rotuje co 5 minut. Okno to czas Unix podzielony przez 300 (zaokrąglony w dół), więc wszyscy klienci
  widzą to samo słowo.
- Słowo wybiera generator liczb losowych zaziarniony numerem okna, więc restart go nie zmienia.
- Odpowiedzi nie ma w API, dopóki runda się nie skończy. Zgadujesz je w grze.
- Do zgadywania dopuszczone są słowa z `words5.txt` (lista pochodzi z systemowego słownika) plus lista odpowiedzi.
- Reguła 18 hasła wymaga bieżącego słowa, więc hasło da się złożyć dopiero po odgadnięciu, albo przez piaskownicę.

## Reguły hasła

Reguły są sprawdzane w tej kolejności. Numer to pozycja w tablicy `rules`.

1. Hasło musi mieć co najmniej 5 znaków.
2. Hasło musi zawierać cyfrę.
3. Hasło musi zawierać wielką literę.
4. Hasło musi zawierać znak specjalny.
5. Cyfry w haśle muszą dawać w sumie 25.
6. Hasło musi zawierać nazwę miesiąca.
7. Hasło musi zawierać liczbę rzymską.
8. Hasło musi zawierać słowo z brainrotu (sigma, rizz, skibidi, gyatt, mewing, fanum tax, aura albo sigeon).
9. Hasło musi zawierać frazę „ohio final boss”. Ohio nie jest opcjonalne.
10. Hasło musi zawierać frazę „six seven”. Nie pytaj, co to znaczy.
11. Hasło musi zawierać emoji. Moai patrzy.
12. Hasło musi mieć co najmniej 7 samogłosek. Samogłoski płacą czynsz.
13. Hasło musi zawierać słowo „cantina”. Nie obsługujemy waszego rodzaju.
14. Hasło nie może zawierać słowa „password”. Bądź oryginalny.
15. Hasło musi zawierać ten link: https://www.youtube.com/watch?v=dQw4w9WgXcQ (wiesz, o co chodzi).
16. Hasło musi zatwierdzić sigma o 3 nad ranem. Sigma zatwierdza.
17. Hasło musi zawierać frazę „skibidi toilet” na finałową walkę.
18. Hasło musi zawierać bieżące słowo Wordle. Zgadnij je w grze.
19. Hasło musi zawierać „sus”. Sus.
20. Hasło musi zawierać „bussin”. Bez ściemy.
21. Hasło musi zawierać „no cap”. Bądź szczery.
22. Hasło musi zawierać „fr fr”. Na serio.
23. Hasło musi zawierać „slay”. Tylko królowe.
24. Hasło musi zawierać „delulu”. Solucjonizm jest w porządku.
25. Hasło musi zawierać „npc”. Przestań nim być.
26. Hasło musi zawierać „touch grass”. Wyjdź na dwór.
27. Hasło musi zawierać „it's giving”. Vibe to typ danych.
28. Hasło musi zawierać „main character”. Reszta to tło.
29. Hasło musi zawierać „ate and left no crumbs”. Pełny odjazd.
30. Hasło musi zawierać „gigachad”. Chad jest wymagany.
31. Hasło musi zawierać „amogus”. Sus.
32. Hasło musi zawierać „mos eisley”. Dalej, dalej.
33. Hasło musi zawierać „han shot first”. Nie dyskutuj.
34. Hasło musi zawierać „kessel run”. Dwanaście parseków to nie jednostka czasu.
35. Hasło musi zawierać „jabba”. Jabba chce swojego.
36. Hasło musi zawierać „bruh”. Bruh.
37. Hasło musi zawierać „lol” albo „lmao”. Śmiech to zgoda.
38. Hasło musi zawierać „ratio”. Zratioowany.
39. Hasło musi zawierać co najmniej 3 wielkie litery. Krzyk to funkcja.
40. Hasło nie może mieć 4 takich samych znaków z rzędu. Przestań sprintować.
41. Hasło nie może być palindromem. Lustrzany rizz jest zabroniony.
42. Liczba znaków hasła musi być liczbą pierwszą. Matematyka patrzy.
43. Hasło musi zawierać cyfrę pierwszą (2, 3, 5 albo 7).
44. Hasło musi zawierać znak @. Oznacz kogoś.
45. Hasło musi zawierać hashtag #. #blessed
46. Hasło musi zawierać „chad” albo „stacy”. Wybierz stronę.

## Sposób sprawdzania

- **Długość** liczy znaki Unicode, więc emoji to jeden znak.
- **Cyfry w sumie 25** sumują tylko cyfry ASCII `0–9`.
- **Nazwy miesięcy, słowa z brainrotu i inne frazy** są dopasowywane bez wielkości liter.
- **Liczba rzymska** szuka ciągów wielkich liter `I V X L C D M` i akceptuje tylko poprawne liczby.
- **Samogłoski** to `a e i o u ó ą ę`.
- **Link** musi wystąpić dokładnie, z tą samą wielkością liter. Jego cyfry `4` i `9` liczą się do reguły 5.
- **Palindrom** porównuje znaki hasła z jego odwrotnością.
- **Liczba pierwsza** dotyczy liczby znaków hasła.
- **Słowo Wordle** (reguła 18) sprawdzane jest z bieżącym słowem, bez względu na wielkość liter.

## Uruchomienie

```bash
go test ./...
PORT=8081 go run .
```

## Znane ograniczenia

- Pokoje i hasło główne są tylko w pamięci. Restart je czyści.
- Brak logowania i limitów zapytań. Kto zna kod pokoju, może zmienić jego hasło.
- Piaskownica (`POST /check`) jest bez limitu, więc przez wiele zapytań da się odgadnąć bieżące słowo Wordle.
- Lista słów z systemowego słownika zawiera rzadkie słowa, których nie ma w oficjalnym Wordle.
- Reguły są stylizowaną wersją gry, a nie wierną kopią neal.fun.
