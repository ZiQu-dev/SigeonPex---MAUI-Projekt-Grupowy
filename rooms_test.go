package main

import (
	"net/http"
	"net/http/httptest"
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

func readState(t *testing.T, conn *websocket.Conn) stateMsg {
	t.Helper()
	var msg stateMsg
	if err := conn.ReadJSON(&msg); err != nil {
		t.Fatalf("read: %v", err)
	}
	if msg.Type != "state" {
		t.Fatalf("type = %q, want state", msg.Type)
	}
	return msg
}

func TestRoomBroadcastsMainPasswordToBothPlayers(t *testing.T) {
	srv := httptest.NewServer(newMux())
	defer srv.Close()

	a := dial(t, srv, "duo")
	b := dial(t, srv, "duo")
	if got := readState(t, a); got.Password != "" {
		t.Fatalf("new room password = %q, want empty", got.Password)
	}
	readState(t, b)

	if err := a.WriteJSON(setMsg{Type: "set", Password: "March997!"}); err != nil {
		t.Fatal(err)
	}
	for name, conn := range map[string]*websocket.Conn{"a": a, "b": b} {
		got := readState(t, conn)
		if got.Password != "March997!" {
			t.Fatalf("%s got password %q", name, got.Password)
		}
		if len(got.Check.Rules) == 0 {
			t.Fatalf("%s got no rule results", name)
		}
	}
}

func TestRoomCodeIsValidated(t *testing.T) {
	srv := httptest.NewServer(newMux())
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
