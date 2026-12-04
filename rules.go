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

var months = []string{"january", "february", "march", "april", "may", "june",
	"july", "august", "september", "october", "november", "december"}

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
		if strings.ContainsRune("aeiou", r) {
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
	{"Your password must be at least 5 characters.", func(p string) bool {
		return utf8.RuneCountInString(p) >= 5
	}},
	{"Your password must include a number.", func(p string) bool {
		return strings.ContainsFunc(p, unicode.IsDigit)
	}},
	{"Your password must include an uppercase letter.", func(p string) bool {
		return upperCount(p) >= 1
	}},
	{"Your password must include a special character.", func(p string) bool {
		return strings.ContainsFunc(p, func(r rune) bool {
			return !unicode.IsLetter(r) && !unicode.IsDigit(r)
		})
	}},
	{"The digits in your password must add up to 25.", func(p string) bool {
		return digitSum(p) == 25
	}},
	{"Your password must include a month of the year.", hasAny(months...)},
	{"Your password must include a Roman numeral.", func(p string) bool {
		for _, tok := range romanToken.FindAllString(p, -1) {
			if romanValid.MatchString(tok) {
				return true
			}
		}
		return false
	}},
	{"Your password must include a brainrot word (sigma, rizz, skibidi, gyatt, mewing, fanum tax, aura or sigeon).", hasAny("sigma", "rizz", "skibidi", "gyatt", "mewing", "fanum tax", "aura", "sigeon")},
	{"Your password must include the words \"ohio final boss\". Ohio is not optional.", has("ohio final boss")},
	{"Your password must include \"six seven\". Do not ask what it means.", has("six seven")},
	{"Your password must include an emoji. The moai is watching.", func(p string) bool {
		return strings.ContainsFunc(p, isEmoji)
	}},
	{"Your password must contain at least 7 vowels. Vowels pay rent.", func(p string) bool {
		return vowelCount(p) >= 7
	}},
	{"Your password must include the word \"cantina\". We don't serve your kind here.", has("cantina")},
	{"Your password may not include the word \"password\". Be original.", func(p string) bool {
		return !has("password")(p)
	}},
	{"Your password must include this link: " + rickRoll + " (you know what it is).", func(p string) bool {
		return strings.Contains(p, rickRoll)
	}},
	{"Your password must be approved by a sigma at 3 AM. The sigma approves.", hasAny("sigma", "aura")},
	{"Your password must contain the phrase \"skibidi toilet\" for the final boss fight.", has("skibidi toilet")},
	{"Your password must include the current Wordle answer (GET /wordle, rotates every 5 minutes).", func(p string) bool {
		return strings.Contains(strings.ToLower(p), currentWordle())
	}},
	{"Your password must include \"sus\". Sus.", has("sus")},
	{"Your password must include \"bussin\". No cap.", has("bussin")},
	{"Your password must include \"no cap\". Be honest.", has("no cap")},
	{"Your password must include \"fr fr\". On god.", has("fr fr")},
	{"Your password must include \"slay\". Queen behavior only.", has("slay")},
	{"Your password must include \"delulu\". Solutionism is valid.", has("delulu")},
	{"Your password must include \"npc\". Stop being one.", has("npc")},
	{"Your password must include \"touch grass\". Go outside.", has("touch grass")},
	{"Your password must include \"it's giving\". Vibes are a data type.", has("it's giving")},
	{"Your password must include \"main character\". Everyone else is background.", has("main character")},
	{"Your password must include \"ate and left no crumbs\". Full send.", has("ate and left no crumbs")},
	{"Your password must include \"gigachad\". The chad is required.", has("gigachad")},
	{"Your password must include \"amogus\". Sus.", has("amogus")},
	{"Your password must include \"mos eisley\". Move along, move along.", has("mos eisley")},
	{"Your password must include \"han shot first\". Do not argue.", has("han shot first")},
	{"Your password must include \"kessel run\". Twelve parsecs, not a unit of time.", has("kessel run")},
	{"Your password must include \"jabba\". Jabba wants his cut.", has("jabba")},
	{"Your password must include \"bruh\". Bruh.", has("bruh")},
	{"Your password must include \"lol\" or \"lmao\". Laughing is compliance.", hasAny("lol", "lmao")},
	{"Your password must include \"ratio\". Ratioed.", has("ratio")},
	{"Your password must include at least 3 uppercase letters. Shouting is a feature.", func(p string) bool {
		return upperCount(p) >= 3
	}},
	{"Your password may not contain 4 identical characters in a row. Stop sprinting.", func(p string) bool {
		return maxRun(p) < 4
	}},
	{"Your password must not be a palindrome. Mirror rizz is not allowed.", func(p string) bool {
		return !isPalindrome(p)
	}},
	{"Your password must have a prime number of characters. Math is watching.", func(p string) bool {
		return isPrime(utf8.RuneCountInString(p))
	}},
	{"Your password must contain a prime digit (2, 3, 5 or 7).", func(p string) bool {
		return strings.ContainsAny(p, "2357")
	}},
	{"Your password must include an @ sign. Mention someone.", has("@")},
	{"Your password must include a # hashtag. #blessed", has("#")},
	{"Your password must include \"chad\" or \"stacy\". Pick a side.", hasAny("chad", "stacy")},
}
