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
	clients  map[*client]struct{}
}

type client struct {
	conn *websocket.Conn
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
		r = &room{clients: map[*client]struct{}{}}
		r.game.reset(now())
		h.rooms[code] = r
	}
	return r
}

func (h *hub) run(every time.Duration) {
	ticker := time.NewTicker(every)
	for range ticker.C {
		h.mu.Lock()
		rooms := make([]*room, 0, len(h.rooms))
		for _, r := range h.rooms {
			rooms = append(rooms, r)
		}
		h.mu.Unlock()

		for _, r := range rooms {
			r.mu.Lock()
			if r.game.refresh(now()) {
				r.broadcastLocked(now())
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
	c := &client{conn: conn}

	r.mu.Lock()
	r.clients[c] = struct{}{}
	err = conn.WriteJSON(r.stateLocked(now()))
	if err == nil {
		r.broadcastPresenceLocked()
	}
	r.mu.Unlock()
	if err != nil {
		r.remove(c)
		return
	}
	defer r.remove(c)

	for {
		var in inbound
		if err := conn.ReadJSON(&in); err != nil {
			return
		}
		r.handle(c, in)
	}
}

func (r *room) handle(c *client, in inbound) {
	r.mu.Lock()
	defer r.mu.Unlock()
	t := now()
	r.game.refresh(t)

	switch in.Type {
	case "password":
		r.password = in.Text
		res := check(r.password)
		r.sendToOthersLocked(c, outbound{Type: "password", Password: r.password, Check: &res})
		r.sendLocked(c, outbound{Type: "check", Check: &res})
	case "draft":
		r.game.setDraft(in.Text)
		r.sendToOthersLocked(c, outbound{Type: "draft", Text: r.game.draft})
	case "guess":
		if err := r.game.submit(); err != nil {
			r.sendLocked(c, outbound{Type: "error", Text: err.Error()})
			return
		}
		r.broadcastLocked(t)
	case "typing":
		r.sendToOthersLocked(c, outbound{Type: "typing", Text: in.Text})
	case "sync":
		r.sendLocked(c, r.stateLocked(t))
	}
}

func (r *room) sendToOthersLocked(c *client, msg outbound) {
	for other := range r.clients {
		if other != c {
			r.sendLocked(other, msg)
		}
	}
}

func (r *room) stateLocked(t time.Time) outbound {
	r.game.refresh(t)
	view := r.game.view(t)
	result := check(r.password)
	return outbound{Type: "state", Password: r.password, Check: &result, Wordle: &view}
}

func (r *room) broadcastLocked(t time.Time) {
	msg := r.stateLocked(t)
	for c := range r.clients {
		r.sendLocked(c, msg)
	}
}

func (r *room) sendLocked(c *client, msg outbound) {
	if err := c.conn.WriteJSON(msg); err != nil {
		log.Printf("zapis do pokoju: %v", err)
	}
}

func (r *room) remove(c *client) {
	r.mu.Lock()
	delete(r.clients, c)
	r.broadcastPresenceLocked()
	r.mu.Unlock()
}

func (r *room) broadcastPresenceLocked() {
	msg := outbound{Type: "presence", Count: len(r.clients)}
	for c := range r.clients {
		r.sendLocked(c, msg)
	}
}
