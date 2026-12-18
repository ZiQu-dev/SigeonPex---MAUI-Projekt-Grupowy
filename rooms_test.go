package main

import (
	"net/http"
	"net/http/httptest"
	"slices"
	"strings"
	"testing"

	"github.com/gorilla/websocket"
)

func dial(t *testing.T, srv *httptest.Server, code string) *websocket.Conn {
	t.Helper()
	url := "ws" + strings.TrimPrefix(srv.URL, "http") + "/rooms/" + code + "/ws"
	conn, _, err := websocket.DefaultDialer.Dial(url, nil)
	if err != nil {
		t.Fatalf("dial %s: %v", url, err)
	}
	t.Cleanup(func() { conn.Close() })
	return conn
}

// pair łączy dwóch graczy z tym samym pokojem i czeka na ich pierwszy stan.
func pair(t *testing.T, code string) (*websocket.Conn, *websocket.Conn) {
	t.Helper()
	srv := httptest.NewServer(newMux(newHub()))
	t.Cleanup(srv.Close)
	a := dial(t, srv, code)
	b := dial(t, srv, code)
	readType(t, a, "state")
	readType(t, b, "state")
	return a, b
}

func readType(t *testing.T, conn *websocket.Conn, want string) outbound {
	t.Helper()
	serverTypes := []string{"state", "password", "check", "draft", "typing", "error", "presence"}
	for {
		var msg outbound
		if err := conn.ReadJSON(&msg); err != nil {
			t.Fatalf("read: %v", err)
		}
		if msg.Type == want {
			return msg
		}
		if !slices.Contains(serverTypes, msg.Type) {
			t.Fatalf("unexpected type %q", msg.Type)
		}
	}
}

func TestPasswordIsSharedLive(t *testing.T) {
	a, b := pair(t, "duo")

	if err := a.WriteJSON(inbound{Type: "password", Text: "Marzec"}); err != nil {
		t.Fatal(err)
	}
	if got := readType(t, b, "password"); got.Password != "Marzec" {
		t.Fatalf("b got password %q", got.Password)
	}
	if got := readType(t, a, "check"); got.Check == nil || got.Check.Valid {
		t.Fatalf("a should get its own rule result, got %+v", got.Check)
	}
}

func TestTypingIsRelayedToTheOthers(t *testing.T) {
	a, b := pair(t, "pisanie")

	if err := a.WriteJSON(inbound{Type: "typing", Text: "password"}); err != nil {
		t.Fatal(err)
	}
	if got := readType(t, b, "typing"); got.Text != "password" {
		t.Fatalf("typing field = %q", got.Text)
	}
}

func TestGuessIsSharedAndSolves(t *testing.T) {
	a, b := pair(t, "wordle")

	answer := currentWordle()
	if err := a.WriteJSON(inbound{Type: "draft", Text: answer}); err != nil {
		t.Fatal(err)
	}
	if got := readType(t, b, "draft"); got.Text != answer {
		t.Fatalf("b got draft %q", got.Text)
	}
	if err := a.WriteJSON(inbound{Type: "guess"}); err != nil {
		t.Fatal(err)
	}
	for name, conn := range map[string]*websocket.Conn{"a": a, "b": b} {
		got := readType(t, conn, "state")
		if got.Wordle == nil || !got.Wordle.Solved || got.Wordle.Answer != answer {
			t.Fatalf("%s: round not solved, got %+v", name, got.Wordle)
		}
	}
}

func TestUnknownWordIsReportedOnlyToSender(t *testing.T) {
	a, b := pair(t, "slowo")

	if err := a.WriteJSON(inbound{Type: "draft", Text: "zzzzz"}); err != nil {
		t.Fatal(err)
	}
	readType(t, b, "draft")
	if err := a.WriteJSON(inbound{Type: "guess"}); err != nil {
		t.Fatal(err)
	}
	if got := readType(t, a, "error"); !strings.Contains(got.Text, "słowniku") {
		t.Fatalf("error text = %q", got.Text)
	}
}

func TestRoomCodeIsValidated(t *testing.T) {
	srv := httptest.NewServer(newMux(newHub()))
	defer srv.Close()

	resp, err := http.Get(srv.URL + "/rooms/BAD%20CODE/ws")
	if err != nil {
		t.Fatal(err)
	}
	resp.Body.Close()
	if resp.StatusCode != http.StatusBadRequest {
		t.Fatalf("status = %d, want 400", resp.StatusCode)
	}
}

func TestSyncReturnsStateToSenderOnly(t *testing.T) {
	a, _ := pair(t, "sync")

	if err := a.WriteJSON(inbound{Type: "sync"}); err != nil {
		t.Fatal(err)
	}
	if got := readType(t, a, "state"); got.Wordle == nil {
		t.Fatal("sync did not return wordle state")
	}
}

func TestPresenceCountsPlayers(t *testing.T) {
	srv := httptest.NewServer(newMux(newHub()))
	defer srv.Close()

	a := dial(t, srv, "obecni")
	readType(t, a, "state")
	if got := readType(t, a, "presence"); got.Count != 1 {
		t.Fatalf("first presence = %d, want 1", got.Count)
	}
	b := dial(t, srv, "obecni")
	if got := readType(t, a, "presence"); got.Count != 2 {
		t.Fatalf("presence count = %d, want 2", got.Count)
	}
	readType(t, b, "state")
	b.Close()
	if got := readType(t, a, "presence"); got.Count != 1 {
		t.Fatalf("after leave count = %d, want 1", got.Count)
	}
}
