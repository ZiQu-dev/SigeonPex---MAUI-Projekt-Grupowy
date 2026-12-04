# Zasady pracy z repozytorium

1. Przed pushem sprawdź stan: `git fetch`, `git status --short --branch` i `git diff --stat`.
   Jeśli zdalna gałąź ma commity, których nie ma lokalnie, zatrzymaj się i zapytaj.
2. Nie dodawaj sekretów (hasła, klucze, tokeny, pliki `.env`). Pomijane są `bin/`, `obj/`
   i `.idea/`, zgodnie z `.gitignore`.
3. Dziel zmiany na logiczne commity (np. backend, frontend, dokumentacja).
   Opisy po polsku, krótkie, w stylu „Backend: ...”, „Frontend: ...”.
4. Autor commita: Mateusz Korniak <developer@mateuszkorniak.pl>, a w stopce współautor
   `Co-authored-by: Mateusz Niemiec <luminal.mn@gmail.com>`. Nie zmieniaj globalnej konfiguracji gita:

   ```bash
   git -c user.name="Mateusz Korniak" -c user.email="developer@mateuszkorniak.pl" \
     commit -m "Opis zmiany

   Co-authored-by: Mateusz Niemiec <luminal.mn@gmail.com>"
   ```

5. Push przez `gh` jako pomocnik logowania:

   ```bash
   git -c credential.helper= -c credential.helper='!gh auth git-credential' push origin main
   ```

6. Nigdy nie rób force pusha, rebase'u ani nie przepisuj historii bez wyraźnej zgody.
7. Na końcu sprawdź `git status --short --branch` (bez różnic względem `origin/main`)
   i `git log --oneline -5`.
8. Każda zmiana ma być zcommitowana i wyglądać na napisaną przez człowieka.
