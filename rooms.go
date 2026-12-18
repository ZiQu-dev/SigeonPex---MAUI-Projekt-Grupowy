package main

import (
	"log"
	"net/http"
	"regexp"
	"sync"
	"time"

	"github.com/gorilla/websocket"
)

var roomCode = regexp.MustCompile(`^[a-z0-9-]{1,32}$`)

var upgrader = websocket.Upgrader{}

type hub struct {
	mu    sync.Mutex
	rooms map[string]*room
}

type room struct {
	mu       sync.Mutex
	password string
	game     wordleGame
	clients  map[*websocket.Conn]bool
}

type inbound struct {
	Type string `json:"type"`
	Text string `json:"text"`
}

type outbound struct {
	Type     string         `json:"type"`
	Password string         `json:"password,omitempty"`
	Check    *checkResponse `json:"check,omitempty"`
	Wordle   *wordleView    `json:"wordle,omitempty"`
	Text     string         `json:"text,omitempty"`
	Count    int            `json:"count,omitempty"`
}

func newHub() *hub {
	return &hub{rooms: map[string]*room{}}
}

func (h *hub) room(code string) *room {
	h.mu.Lock()
	defer h.mu.Unlock()
	r, ok := h.rooms[code]
	if !ok {
		r = &room{clients: map[*websocket.Conn]bool{}}
		r.game.reset(time.Now())
		h.rooms[code] = r
	}
	return r
}

func (h *hub) run(every time.Duration) {
	for range time.Tick(every) {
		h.mu.Lock()
		rooms := make([]*room, 0, len(h.rooms))
		for _, r := range h.rooms {
			rooms = append(rooms, r)
		}
		h.mu.Unlock()

		for _, r := range rooms {
			r.mu.Lock()
			t := time.Now()
			if r.game.refresh(t) {
				r.broadcastLocked(r.stateLocked(t), nil)
			}
			r.mu.Unlock()
		}
	}
}

func (h *hub) serveWS(w http.ResponseWriter, req *http.Request) {
	code := req.PathValue("code")
	if !roomCode.MatchString(code) {
		http.Error(w, "kod pokoju: 1–32 znaki a–z, 0–9 lub -", http.StatusBadRequest)
		return
	}
	conn, err := upgrader.Upgrade(w, req, nil)
	if err != nil {
		return
	}
	defer conn.Close()
	conn.SetReadLimit(4096)

	r := h.room(code)
	r.join(conn)
	defer r.remove(conn)

	for {
		var in inbound
		if err := conn.ReadJSON(&in); err != nil {
			return
		}
		r.handle(conn, in)
	}
}

func (r *room) join(c *websocket.Conn) {
	r.mu.Lock()
	defer r.mu.Unlock()
	t := time.Now()
	r.game.refresh(t)
	r.clients[c] = true
	r.sendLocked(c, r.stateLocked(t))
	r.broadcastPresenceLocked()
}

func (r *room) remove(c *websocket.Conn) {
	r.mu.Lock()
	defer r.mu.Unlock()
	delete(r.clients, c)
	r.broadcastPresenceLocked()
}

func (r *room) handle(c *websocket.Conn, in inbound) {
	r.mu.Lock()
	defer r.mu.Unlock()
	t := time.Now()
	r.game.refresh(t)

	switch in.Type {
	case "password":
		r.password = in.Text
		res := check(r.password)
		r.broadcastLocked(outbound{Type: "password", Password: r.password, Check: &res}, c)
		r.sendLocked(c, outbound{Type: "check", Check: &res})
	case "draft":
		r.game.setDraft(in.Text)
		r.broadcastLocked(outbound{Type: "draft", Text: r.game.draft}, c)
	case "guess":
		if err := r.game.submit(); err != nil {
			r.sendLocked(c, outbound{Type: "error", Text: err.Error()})
			return
		}
		r.broadcastLocked(r.stateLocked(t), nil)
	case "typing":
		r.broadcastLocked(outbound{Type: "typing", Text: in.Text}, c)
	case "sync":
		r.sendLocked(c, r.stateLocked(t))
	}
}

func (r *room) stateLocked(t time.Time) outbound {
	view := r.game.view(t)
	result := check(r.password)
	return outbound{Type: "state", Password: r.password, Check: &result, Wordle: &view}
}

// Zapisy do połączeń tylko pod r.mu: gorilla/websocket nie obsługuje równoległych zapisów.
func (r *room) broadcastLocked(msg outbound, except *websocket.Conn) {
	for c := range r.clients {
		if c != except {
			r.sendLocked(c, msg)
		}
	}
}

func (r *room) broadcastPresenceLocked() {
	r.broadcastLocked(outbound{Type: "presence", Count: len(r.clients)}, nil)
}

func (r *room) sendLocked(c *websocket.Conn, msg outbound) {
	if err := c.WriteJSON(msg); err != nil {
		log.Printf("zapis do pokoju: %v", err)
	}
}
