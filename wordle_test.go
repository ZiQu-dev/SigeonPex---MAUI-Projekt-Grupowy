package main

import (
	"reflect"
	"testing"
	"time"
)

func TestScoreHandlesDuplicateLetters(t *testing.T) {
	got := score("speed", "abide")
	want := []string{markAbsent, markAbsent, markPresent, markAbsent, markPresent}
	if !reflect.DeepEqual(got, want) {
		t.Fatalf("score = %v, want %v", got, want)
	}
}

func TestScoreMarksCorrectFirst(t *testing.T) {
	got := score("crane", "crate")
	want := []string{markCorrect, markCorrect, markCorrect, markAbsent, markCorrect}
	if !reflect.DeepEqual(got, want) {
		t.Fatalf("score = %v, want %v", got, want)
	}
}

func TestEveryAnswerIsAGuess(t *testing.T) {
	for _, a := range answers {
		if !guessList[a] {
			t.Fatalf("answer %q missing from the guess list", a)
		}
	}
}

func TestSubmitRejectsUnknownWord(t *testing.T) {
	var g wordleGame
	g.reset(time.Unix(1_700_000_100, 0))
	g.setDraft("zzzzz")
	if err := g.submit(); err == nil {
		t.Fatal("expected an error for a word outside the dictionary")
	}
}

func TestRoundRotatesEvery5Minutes(t *testing.T) {
	base := time.Unix(1_700_000_100, 0)
	var g wordleGame
	g.reset(base)
	if g.refresh(base.Add(4 * time.Minute)) {
		t.Fatal("round rotated inside the same window")
	}
	if !g.refresh(base.Add(5 * time.Minute)) {
		t.Fatal("round did not rotate on the next window")
	}
	if v := g.view(base.Add(4 * time.Minute)); v.SecondsLeft != 60 {
		t.Fatalf("seconds_left = %d, want 60", v.SecondsLeft)
	}
}

func TestAnswerRevealedOnlyAfterRoundEnds(t *testing.T) {
	base := time.Unix(1_700_000_100, 0)
	var g wordleGame
	g.reset(base)
	if v := g.view(base); v.Answer != "" {
		t.Fatalf("answer leaked during the round: %q", v.Answer)
	}
	g.setDraft(g.answer)
	if err := g.submit(); err != nil {
		t.Fatal(err)
	}
	if v := g.view(base); !v.Solved || v.Answer != g.answer {
		t.Fatalf("solved round should reveal the answer, got %+v", v)
	}
}
