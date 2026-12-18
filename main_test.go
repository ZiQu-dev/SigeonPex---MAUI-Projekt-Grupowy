package main

import (
	"bytes"
	"encoding/json"
	"net/http"
	"net/http/httptest"
	"strings"
	"testing"
	"unicode/utf8"
)

func validPassword() string {
	parts := []string{
		"Marzec", "sigma", "ohio final boss", "six seven", "🗿", "cantina", rickRoll, "39",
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
	res := check(strings.ReplaceAll(validPassword(), currentWordle(), ""))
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

func TestCheckHandler(t *testing.T) {
	srv := newMux(newHub())

	rec := httptest.NewRecorder()
	body, _ := json.Marshal(map[string]string{"password": validPassword()})
	srv.ServeHTTP(rec, httptest.NewRequest(http.MethodPost, "/check", bytes.NewReader(body)))
	var out checkResponse
	if rec.Code != http.StatusOK || json.Unmarshal(rec.Body.Bytes(), &out) != nil || !out.Valid {
		t.Fatalf("POST /check valid: status %d body %q", rec.Code, rec.Body.String())
	}

	rec = httptest.NewRecorder()
	srv.ServeHTTP(rec, httptest.NewRequest(http.MethodPost, "/check", bytes.NewBufferString(`nie json`)))
	if rec.Code != http.StatusBadRequest {
		t.Fatalf("invalid JSON status = %d, want 400", rec.Code)
	}
}

func TestStatusPageAndJSON(t *testing.T) {
	srv := newMux(newHub())

	rec := httptest.NewRecorder()
	srv.ServeHTTP(rec, httptest.NewRequest(http.MethodGet, "/", nil))
	if rec.Code != http.StatusOK || !strings.Contains(rec.Body.String(), "Reguły") {
		t.Fatalf("GET /: status %d", rec.Code)
	}

	rec = httptest.NewRecorder()
	srv.ServeHTTP(rec, httptest.NewRequest(http.MethodGet, "/status", nil))
	var st statusView
	if err := json.Unmarshal(rec.Body.Bytes(), &st); err != nil || st.Rules != len(rules) {
		t.Fatalf("GET /status: %q (%v)", rec.Body.String(), err)
	}
}
