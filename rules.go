package main

import (
	"regexp"
	"strings"
	"unicode"
	"unicode/utf8"
)

type rule struct {
	Text  string
	Check func(p string) bool
}

const rickRoll = "https://www.youtube.com/watch?v=dQw4w9WgXcQ"

var months = []string{"styczeń", "luty", "marzec", "kwiecień", "maj", "czerwiec",
	"lipiec", "sierpień", "wrzesień", "październik", "listopad", "grudzień"}

var romanToken = regexp.MustCompile(`[IVXLCDM]+`)
var romanValid = regexp.MustCompile(`^M{0,3}(CM|CD|D?C{0,3})(XC|XL|L?X{0,3})(IX|IV|V?I{0,3})$`)

func has(sub string) func(string) bool {
	return func(p string) bool { return strings.Contains(strings.ToLower(p), sub) }
}

func hasAny(subs ...string) func(string) bool {
	return func(p string) bool {
		for _, s := range subs {
			if has(s)(p) {
				return true
			}
		}
		return false
	}
}

func digitSum(p string) int {
	sum := 0
	for _, r := range p {
		if r >= '0' && r <= '9' {
			sum += int(r - '0')
		}
	}
	return sum
}

func vowelCount(p string) int {
	n := 0
	for _, r := range strings.ToLower(p) {
		if strings.ContainsRune("aeiouóąę", r) {
			n++
		}
	}
	return n
}

func upperCount(p string) int {
	n := 0
	for _, r := range p {
		if unicode.IsUpper(r) {
			n++
		}
	}
	return n
}

func maxRun(p string) int {
	best, run := 0, 0
	var prev rune = -1
	for _, r := range p {
		if r == prev {
			run++
		} else {
			run, prev = 1, r
		}
		if run > best {
			best = run
		}
	}
	return best
}

func isPalindrome(p string) bool {
	r := []rune(p)
	for i, j := 0, len(r)-1; i < j; i, j = i+1, j-1 {
		if r[i] != r[j] {
			return false
		}
	}
	return true
}

func isPrime(n int) bool {
	if n < 2 {
		return false
	}
	for d := 2; d*d <= n; d++ {
		if n%d == 0 {
			return false
		}
	}
	return true
}

func isEmoji(r rune) bool {
	return (r >= 0x1F000 && r <= 0x1FAFF) || (r >= 0x2600 && r <= 0x27BF)
}

var rules = []rule{
	{"Hasło musi mieć co najmniej 5 znaków.", func(p string) bool {
		return utf8.RuneCountInString(p) >= 5
	}},
	{"Hasło musi zawierać cyfrę.", func(p string) bool {
		return strings.ContainsFunc(p, unicode.IsDigit)
	}},
	{"Hasło musi zawierać wielką literę.", func(p string) bool {
		return upperCount(p) >= 1
	}},
	{"Hasło musi zawierać znak specjalny.", func(p string) bool {
		return strings.ContainsFunc(p, func(r rune) bool {
			return !unicode.IsLetter(r) && !unicode.IsDigit(r)
		})
	}},
	{"Cyfry w haśle muszą dawać w sumie 25.", func(p string) bool {
		return digitSum(p) == 25
	}},
	{"Hasło musi zawierać nazwę miesiąca.", hasAny(months...)},
	{"Hasło musi zawierać liczbę rzymską.", func(p string) bool {
		for _, tok := range romanToken.FindAllString(p, -1) {
			if romanValid.MatchString(tok) {
				return true
			}
		}
		return false
	}},
	{"Hasło musi zawierać słowo z brainrotu (sigma, rizz, skibidi, gyatt, mewing, fanum tax, aura albo sigeon).", hasAny("sigma", "rizz", "skibidi", "gyatt", "mewing", "fanum tax", "aura", "sigeon")},
	{"Hasło musi zawierać frazę „ohio final boss”. Ohio nie jest opcjonalne.", has("ohio final boss")},
	{"Hasło musi zawierać frazę „six seven”. Nie pytaj, co to znaczy.", has("six seven")},
	{"Hasło musi zawierać emoji. Moai patrzy.", func(p string) bool {
		return strings.ContainsFunc(p, isEmoji)
	}},
	{"Hasło musi mieć co najmniej 7 samogłosek. Samogłoski płacą czynsz.", func(p string) bool {
		return vowelCount(p) >= 7
	}},
	{"Hasło musi zawierać słowo „cantina”. Nie obsługujemy waszego rodzaju.", has("cantina")},
	{"Hasło nie może zawierać słowa „password”. Bądź oryginalny.", func(p string) bool {
		return !has("password")(p)
	}},
	{"Hasło musi zawierać ten link: " + rickRoll + " (wiesz, o co chodzi).", func(p string) bool {
		return strings.Contains(p, rickRoll)
	}},
	{"Hasło musi zatwierdzić sigma o 3 nad ranem. Sigma zatwierdza.", hasAny("sigma", "aura")},
	{"Hasło musi zawierać frazę „skibidi toilet” na finałową walkę.", has("skibidi toilet")},
	{"Hasło musi zawierać bieżące słowo Wordle. Zgadnij je w grze.", func(p string) bool {
		return strings.Contains(strings.ToLower(p), currentWordle())
	}},
	{"Hasło musi zawierać „sus”. Sus.", has("sus")},
	{"Hasło musi zawierać „bussin”. Bez ściemy.", has("bussin")},
	{"Hasło musi zawierać „no cap”. Bądź szczery.", has("no cap")},
	{"Hasło musi zawierać „fr fr”. Na serio.", has("fr fr")},
	{"Hasło musi zawierać „slay”. Tylko królowe.", has("slay")},
	{"Hasło musi zawierać „delulu”. Solucjonizm jest w porządku.", has("delulu")},
	{"Hasło musi zawierać „npc”. Przestań nim być.", has("npc")},
	{"Hasło musi zawierać „touch grass”. Wyjdź na dwór.", has("touch grass")},
	{"Hasło musi zawierać „it's giving”. Vibe to typ danych.", has("it's giving")},
	{"Hasło musi zawierać „main character”. Reszta to tło.", has("main character")},
	{"Hasło musi zawierać „ate and left no crumbs”. Pełny odjazd.", has("ate and left no crumbs")},
	{"Hasło musi zawierać „gigachad”. Chad jest wymagany.", has("gigachad")},
	{"Hasło musi zawierać „amogus”. Sus.", has("amogus")},
	{"Hasło musi zawierać „mos eisley”. Dalej, dalej.", has("mos eisley")},
	{"Hasło musi zawierać „han shot first”. Nie dyskutuj.", has("han shot first")},
	{"Hasło musi zawierać „kessel run”. Dwanaście parseków to nie jednostka czasu.", has("kessel run")},
	{"Hasło musi zawierać „jabba”. Jabba chce swojego.", has("jabba")},
	{"Hasło musi zawierać „bruh”. Bruh.", has("bruh")},
	{"Hasło musi zawierać „lol” albo „lmao”. Śmiech to zgoda.", hasAny("lol", "lmao")},
	{"Hasło musi zawierać „ratio”. Zratioowany.", has("ratio")},
	{"Hasło musi zawierać co najmniej 3 wielkie litery. Krzyk to funkcja.", func(p string) bool {
		return upperCount(p) >= 3
	}},
	{"Hasło nie może mieć 4 takich samych znaków z rzędu. Przestań sprintować.", func(p string) bool {
		return maxRun(p) < 4
	}},
	{"Hasło nie może być palindromem. Lustrzany rizz jest zabroniony.", func(p string) bool {
		return !isPalindrome(p)
	}},
	{"Liczba znaków hasła musi być liczbą pierwszą. Matematyka patrzy.", func(p string) bool {
		return isPrime(utf8.RuneCountInString(p))
	}},
	{"Hasło musi zawierać cyfrę pierwszą (2, 3, 5 albo 7).", func(p string) bool {
		return strings.ContainsAny(p, "2357")
	}},
	{"Hasło musi zawierać znak @. Oznacz kogoś.", has("@")},
	{"Hasło musi zawierać hashtag #. #blessed", has("#")},
	{"Hasło musi zawierać „chad” albo „stacy”. Wybierz stronę.", hasAny("chad", "stacy")},
}
