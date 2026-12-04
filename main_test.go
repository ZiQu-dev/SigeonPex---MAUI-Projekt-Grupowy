package main

import (
	"bytes"
	"encoding/json"
	"net/http"
	"net/http/httptest"
	"strings"
	"testing"
	"time"
	"unicode/utf8"
)

func validPassword() string {
	parts := []string{
		"March", "sigma", "ohio final boss", "six seven", "🗿", "cantina", rickRoll, "39",
		"skibidi toilet", currentWordle(), "sus", "bussin", "no cap", "fr fr", "slay",
		"delulu", "NPC", "touch grass", "it's giving", "main character",
		"ate and left no crumbs", "gigachad", "amogus", "mos eisley", "han shot first",
		"kessel run", "jabba", "bruh", "lol", "ratio", "@", "#",
	}
	p := strings.Join(parts, " ")
	pad := []string{"!", "?"}
	for i := 0; !isPrime(utf8.RuneCountInString(p)); i++ {
		p += pad[i%2]
	}
	return p
}

func TestDigitSum(t *testing.T) {
	if got := digitSum("a9b9c7"); got != 25 {
		t.Fatalf("digitSum = %d, want 25", got)
	}
}

func TestEmptyPasswordFailsFirstRule(t *testing.T) {
	res := check("")
	if res.Valid || len(res.Rules) != 1 || res.Rules[0].Passed {
		t.Fatalf("got %+v, want one failed rule", res)
	}
}

func TestValidPasswordPassesAllRules(t *testing.T) {
	res := check(validPassword())
	if !res.Valid || len(res.Rules) != len(rules) {
		t.Fatalf("got valid=%v with %d rules, want valid with all %d", res.Valid, len(res.Rules), len(rules))
	}
	for _, r := range res.Rules {
		if !r.Passed {
			t.Fatalf("rule %q should pass", r.Text)
		}
	}
}

func TestMissingRickRollFailsThatRule(t *testing.T) {
	res := check(strings.Replace(validPassword(), rickRoll, "https://example.com/dQw4w9WgXcQ", 1))
	last := res.Rules[len(res.Rules)-1]
	if res.Valid || last.Passed || !strings.Contains(last.Text, rickRoll) {
		t.Fatalf("expected rick roll rule to fail last, got %+v", res)
	}
}

func TestMissingWordleAnswerFails(t *testing.T) {
	answer := currentWordle()
	res := check(strings.ReplaceAll(validPassword(), answer, ""))
	last := res.Rules[len(res.Rules)-1]
	if res.Valid || last.Passed || !strings.Contains(last.Text, "Wordle") {
		t.Fatalf("expected wordle rule to fail last, got %+v", res)
	}
}

func TestPasswordWordIsBanned(t *testing.T) {
	res := check(validPassword() + " password")
	if res.Valid || res.Rules[len(res.Rules)-1].Passed {
		t.Fatalf("expected the banned-word rule to fail, got %+v", res)
	}
}

func TestWordleRotatesEvery5Minutes(t *testing.T) {
	base := time.Unix(1_700_000_100, 0) // aligned to a 5-minute boundary
	defer func() { now = time.Now }()

	now = func() time.Time { return base }
	a := currentWordle()
	now = func() time.Time { return base.Add(4 * time.Minute) }
	if currentWordle() != a {
		t.Fatalf("answer changed within the same 5-minute window")
	}
	if got := secondsLeft(); got != 60 {
		t.Fatalf("secondsLeft at +4m = %d, want 60", got)
	}
}

func TestHandlers(t *testing.T) {
	srv := newMux()

	rec := httptest.NewRecorder()
	srv.ServeHTTP(rec, httptest.NewRequest(http.MethodGet, "/wordle", nil))
	var wordle map[string]any
	if rec.Code != http.StatusOK || json.Unmarshal(rec.Body.Bytes(), &wordle) != nil || wordle["answer"] != currentWordle() {
		t.Fatalf("GET /wordle: status %d body %q", rec.Code, rec.Body.String())
	}

	body, _ := json.Marshal(map[string]string{"password": validPassword()})
	rec = httptest.NewRecorder()
	srv.ServeHTTP(rec, httptest.NewRequest(http.MethodPost, "/check", bytes.NewReader(body)))
	var out checkResponse
	if rec.Code != http.StatusOK || json.Unmarshal(rec.Body.Bytes(), &out) != nil || !out.Valid {
		t.Fatalf("POST /check valid: status %d body %q", rec.Code, rec.Body.String())
	}

	rec = httptest.NewRecorder()
	srv.ServeHTTP(rec, httptest.NewRequest(http.MethodPost, "/check", bytes.NewBufferString(`not json`)))
	if rec.Code != http.StatusBadRequest {
		t.Fatalf("invalid JSON status = %d, want 400", rec.Code)
	}
}
