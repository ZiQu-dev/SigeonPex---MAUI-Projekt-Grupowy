# Password Game API

A JSON API that imitates the rules of neal.fun's Password Game, with extra rules, brainrot, and a Wordle answer that rotates every 5 minutes.

The server listens on `:8080`. All request and response bodies are JSON.

## Overview

| Method | Path       | Purpose                                             |
|--------|------------|-----------------------------------------------------|
| GET    | `/wordle`  | Get the current Wordle answer and time until rotation |
| POST   | `/check`   | Check a password against the rules                  |
| GET    | `/rooms/{code}/ws` | WebSocket for co-op: shared main password     |

## Endpoints

### `GET /wordle`

Returns the Wordle answer for the current 5-minute window.

**Response `200 OK`**

```json
{
  "answer": "lemon",
  "seconds_left": 210
}
```

| Field          | Type    | Description                                                    |
|----------------|---------|----------------------------------------------------------------|
| `answer`       | string  | Lowercase 5-letter word. Your password must contain it.        |
| `seconds_left` | integer | Seconds until the answer rotates (between 1 and 300).          |

The answer is public by design, so any client can read it and put it in a password.

### `POST /check`

Checks a password against the rules. Rules are revealed in order, like in the game: the response lists the rules up to and including the **first one the password fails**. Rules after that are not shown. If every rule passes, all 46 rules are listed and `valid` is `true`.

**Request**

```http
POST /check
Content-Type: application/json

{"password": "your password here"}
```

| Field      | Type   | Required | Description                                        |
|------------|--------|----------|----------------------------------------------------|
| `password` | string | yes      | The password to check. Body is limited to 4096 bytes. |

**Response `200 OK`**

```json
{
  "valid": false,
  "rules": [
    {"text": "Your password must be at least 5 characters.", "passed": true},
    {"text": "Your password must include a number.", "passed": true},
    {"text": "Your password must include an uppercase letter.", "passed": true},
    {"text": "Your password must include a special character.", "passed": false}
  ]
}
```

| Field           | Type    | Description                                                                 |
|-----------------|---------|-----------------------------------------------------------------------------|
| `valid`         | boolean | `true` only if every rule passed.                                          |
| `rules`         | array   | Rules in order, up to and including the first failed one.                  |
| `rules[].text`  | string  | The rule text shown to the player.                                         |
| `rules[].passed`| boolean | Whether the password satisfies this rule.                                  |

The password is never echoed back in the response.

**Errors**

| Status | When                                                                                   |
|--------|----------------------------------------------------------------------------------------|
| 400    | Body is not valid JSON, or does not match `{"password": "..."}`. Also returned when the body is over 4096 bytes. Plain-text message. |
| 405    | Wrong HTTP method on a known path (Go's router returns this automatically).            |
| 404    | Unknown path.                                                                          |

**Example: rejected at rule 5**

```bash
curl -X POST localhost:8080/check \
  -H 'Content-Type: application/json' \
  -d '{"password":"March99!"}'
```

Digits `9+9` sum to 18, not 25, so rule 5 fails and is the last rule shown.

### `GET /rooms/{code}/ws` (WebSocket)

Co-op room. Both players connect with the same room code and share one **main password**. Any player can replace it; everyone in the room gets the new state at once. The room is created on first join and kept in memory.

- `{code}`: 1–32 characters, `a-z`, `0-9` or `-`. Anything else returns `400` before the upgrade.

**On connect** the server sends the current state:

```json
{"type": "state", "password": "", "check": {"valid": false, "rules": [{"text": "...", "passed": false}]}}
```

**Client → server** to replace the main password:

```json
{"type": "set", "password": "March997!"}
```

**Server → all clients** after every change (same shape as the connect message). `check` is the full rule result for the new password, computed by the server.

Messages with a `type` other than `"set"` are ignored. Messages over 4096 bytes close the connection. The main password is the only shared state; the private sandbox lives only on each device and is checked with `POST /check`.

## Rules

Rules are checked in this order. The number is the position in the `rules` array.

### Basics

1. Your password must be at least 5 characters.
2. Your password must include a number.
3. Your password must include an uppercase letter.
4. Your password must include a special character.
5. The digits in your password must add up to 25.
6. Your password must include a month of the year.
7. Your password must include a Roman numeral.

### Brainrot

8. Your password must include a brainrot word (sigma, rizz, skibidi, gyatt, mewing, fanum tax, aura or sigeon).
9. Your password must include the words "ohio final boss". Ohio is not optional.
10. Your password must include "six seven". Do not ask what it means.
11. Your password must include an emoji. The moai is watching.
12. Your password must contain at least 7 vowels. Vowels pay rent.
13. Your password must include the word "cantina". We don't serve your kind here.
14. Your password may not include the word "password". Be original.
15. Your password must include this link: https://www.youtube.com/watch?v=dQw4w9WgXcQ (you know what it is).
16. Your password must be approved by a sigma at 3 AM. The sigma approves.
17. Your password must contain the phrase "skibidi toilet" for the final boss fight.
18. Your password must include the current Wordle answer (GET /wordle, rotates every 5 minutes).

### Slang

19. Your password must include "sus". Sus.
20. Your password must include "bussin". No cap.
21. Your password must include "no cap". Be honest.
22. Your password must include "fr fr". On god.
23. Your password must include "slay". Queen behavior only.
24. Your password must include "delulu". Solutionism is valid.
25. Your password must include "npc". Stop being one.
26. Your password must include "touch grass". Go outside.
27. Your password must include "it's giving". Vibes are a data type.
28. Your password must include "main character". Everyone else is background.
29. Your password must include "ate and left no crumbs". Full send.
30. Your password must include "gigachad". The chad is required.
31. Your password must include "amogus". Sus.
32. Your password must include "mos eisley". Move along, move along.
33. Your password must include "han shot first". Do not argue.
34. Your password must include "kessel run". Twelve parsecs, not a unit of time.
35. Your password must include "jabba". Jabba wants his cut.
36. Your password must include "bruh". Bruh.
37. Your password must include "lol" or "lmao". Laughing is compliance.
38. Your password must include "ratio". Ratioed.

### Structure

39. Your password must include at least 3 uppercase letters. Shouting is a feature.
40. Your password may not contain 4 identical characters in a row. Stop sprinting.
41. Your password must not be a palindrome. Mirror rizz is not allowed.
42. Your password must have a prime number of characters. Math is watching.
43. Your password must contain a prime digit (2, 3, 5 or 7).
44. Your password must include an @ sign. Mention someone.
45. Your password must include a # hashtag. #blessed
46. Your password must include "chad" or "stacy". Pick a side.

## How each rule is checked

- **Length** counts Unicode characters (runes), so an emoji counts as one.
- **Number** and **uppercase** use Unicode digit and uppercase classes.
- **Special character** is any character that is not a letter or digit. Spaces count.
- **Digit sum** adds only ASCII digits `0`-`9` and must equal exactly 25.
- **Month** and all word rules are case-insensitive substring matches. For example, `March` matches `march`.
- **Roman numeral** finds runs of the uppercase letters `I V X L C D M` and accepts a run that is a valid Roman numeral. The check is case-sensitive, so `m` does not count.
- **Emoji** matches code points in the ranges U+1F000–U+1FAFF and U+2600–U+27BF.
- **Vowels** count `a e i o u` in any case. `y` does not count.
- **Rick Roll link** must appear exactly, with the same case: `https://www.youtube.com/watch?v=dQw4w9WgXcQ`. Its digits `4` and `9` count toward rule 5.
- **No 4 identical characters** fails on four or more of the same character in a row.
- **Palindrome** compares the password's runes with its reverse.
- **Prime length** requires the rune count to be a prime number.
- **Wordle answer** (rule 18) is checked against the answer for the current window, case-insensitively.

## Wordle rotation

- The window is the Unix time divided by 300 (5 minutes), rounded down. All clients see the same answer inside one window.
- The answer is picked from the list below using a random generator seeded with the window number, so it is deterministic and survives restarts.
- `seconds_left` is `300 - (unix_time mod 300)`.

The word list (64 words, all lowercase, all 5 letters):

```
crane slate trace crate roast pilot ghost plant
bread mouse light stone river magic tiger pizza
lemon candy eagle frost grape honey ivory jelly
kayak lunar maple noble olive piano quilt raven
solar tulip ultra vivid whale xenon yacht zebra
brick chair dance eaten flame giant hyper jolly
knife latte mango nerdy ocean pearl quark robin
sugar tango unity vodka waltz young zesty bingo
```

## Example: a password that passes all 46 rules

The Wordle word must be replaced with the current answer from `GET /wordle`. The digits `4 + 9` come from the link, and `3 + 9` come from `39`, which adds up to 25. The `!?` padding makes the length prime.

```
March sigma ohio final boss six seven 🗿 cantina https://www.youtube.com/watch?v=dQw4w9WgXcQ 39 skibidi toilet <WORDLE_ANSWER> sus bussin no cap fr fr slay delulu NPC touch grass it's giving main character ate and left no crumbs gigachad amogus mos eisley han shot first kessel run jabba bruh lol ratio @ #
```

Add `!?` pairs at the end until the length is prime. Each pair adds two characters.

## Running

```bash
go test ./...
go run .
```

`go test` runs the unit and handler tests. `go run .` starts the server on `:8080`.

## Known limits

- The Wordle list is a short built-in list, not the real Wordle answer list.
- The rule set is a stylised imitation of the game, not a faithful copy of neal.fun's rules.
- Rooms and the main password live in memory only; a restart clears them.
- There is no authentication and no rate limiting. Anyone who knows a room code can change its password.
- Oversized bodies return 400, not 413.
