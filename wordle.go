package main

import (
	_ "embed"
	"errors"
	"math/rand"
	"strings"
	"time"
)

//go:embed words5.txt
var guessListRaw string

const (
	rotation    = 5 * time.Minute
	maxAttempts = 6
)

var answers = []string{
	"crane", "slate", "trace", "crate", "roast", "pilot", "ghost", "plant",
	"bread", "mouse", "light", "stone", "river", "magic", "tiger", "pizza",
	"lemon", "candy", "eagle", "frost", "grape", "honey", "ivory", "jelly",
	"kayak", "lunar", "maple", "noble", "olive", "piano", "quilt", "raven",
	"solar", "tulip", "ultra", "vivid", "whale", "xenon", "yacht", "zebra",
	"brick", "chair", "dance", "eaten", "flame", "giant", "hyper", "jolly",
	"knife", "latte", "mango", "nerdy", "ocean", "pearl", "quark", "robin",
	"sugar", "tango", "unity", "vodka", "waltz", "young", "zesty", "bingo",
}

var guessList = buildGuessList(guessListRaw)

var now = time.Now

func buildGuessList(raw string) map[string]bool {
	set := make(map[string]bool)
	for _, w := range strings.Fields(raw) {
		set[w] = true
	}
	for _, a := range answers {
		set[a] = true
	}
	return set
}

func wordleBucket(t time.Time) int64 {
	return t.Unix() / int64(rotation/time.Second)
}

func answerFor(bucket int64) string {
	r := rand.New(rand.NewSource(bucket))
	return answers[r.Intn(len(answers))]
}

func currentWordle() string {
	return answerFor(wordleBucket(now()))
}

func secondsLeft(t time.Time) int {
	s := int64(rotation / time.Second)
	return int(s - t.Unix()%s)
}

const (
	markCorrect = "correct"
	markPresent = "present"
	markAbsent  = "absent"
)

func score(guess, answer string) []string {
	marks := make([]string, len(guess))
	left := make(map[byte]int)
	for i := range guess {
		if guess[i] == answer[i] {
			marks[i] = markCorrect
		} else {
			left[answer[i]]++
		}
	}
	for i := range guess {
		if marks[i] != "" {
			continue
		}
		if left[guess[i]] > 0 {
			marks[i] = markPresent
			left[guess[i]]--
		} else {
			marks[i] = markAbsent
		}
	}
	return marks
}

type guessResult struct {
	Word  string   `json:"word"`
	Marks []string `json:"marks"`
}

type wordleView struct {
	SecondsLeft int           `json:"seconds_left"`
	MaxAttempts int           `json:"max_attempts"`
	Guesses     []guessResult `json:"guesses"`
	Draft       string        `json:"draft"`
	Solved      bool          `json:"solved"`
	Failed      bool          `json:"failed"`
	Answer      string        `json:"answer,omitempty"`
}

type wordleGame struct {
	bucket  int64
	answer  string
	guesses []guessResult
	draft   string
	solved  bool
}

func (g *wordleGame) reset(t time.Time) {
	g.bucket = wordleBucket(t)
	g.answer = answerFor(g.bucket)
	g.guesses = []guessResult{}
	g.draft = ""
	g.solved = false
}

func (g *wordleGame) refresh(t time.Time) bool {
	if wordleBucket(t) == g.bucket {
		return false
	}
	g.reset(t)
	return true
}

func (g *wordleGame) setDraft(s string) {
	var b strings.Builder
	for _, r := range strings.ToLower(s) {
		if r >= 'a' && r <= 'z' && b.Len() < 5 {
			b.WriteRune(r)
		}
	}
	g.draft = b.String()
}

func (g *wordleGame) submit() error {
	switch {
	case g.solved || len(g.guesses) >= maxAttempts:
		return errors.New("Ta runda jest już zakończona.")
	case len(g.draft) != 5:
		return errors.New("Słowo musi mieć 5 liter.")
	case !guessList[g.draft]:
		return errors.New("Tego słowa nie ma w słowniku.")
	}
	g.guesses = append(g.guesses, guessResult{Word: g.draft, Marks: score(g.draft, g.answer)})
	g.solved = g.draft == g.answer
	g.draft = ""
	return nil
}

func (g *wordleGame) view(t time.Time) wordleView {
	failed := !g.solved && len(g.guesses) >= maxAttempts
	v := wordleView{
		SecondsLeft: secondsLeft(t),
		MaxAttempts: maxAttempts,
		Guesses:     g.guesses,
		Draft:       g.draft,
		Solved:      g.solved,
		Failed:      failed,
	}
	if g.solved || failed {
		v.Answer = g.answer
	}
	return v
}
