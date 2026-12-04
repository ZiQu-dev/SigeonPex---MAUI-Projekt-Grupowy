package main

import (
	"log"
	"net/http"
	"regexp"
	"sync"

	"github.com/gorilla/websocket"
)

var roomCode = regexp.MustCompile(`^[a-z0-9-]{1,32}$`)

var upgrader = websocket.Upgrader{}

type hub struct {
	mu    sync.Mutex
	rooms map[string]*room
}

type room struct {
	mu       sync.Mutex // guards password and clients; also serialises broadcasts
	password string
	clients  map[*client]struct{}
}

type client struct {
	conn *websocket.Conn
}

type stateMsg struct {
	Type     string        `json:"type"`
	Password string        `json:"password"`
	Check    checkResponse `json:"check"`
}

type setMsg struct {
	Type     string `json:"type"`
	Password string `json:"password"`
}

func (h *hub) room(code string) *room {
	h.mu.Lock()
	defer h.mu.Unlock()
	r, ok := h.rooms[code]
	if !ok {
		r = &room{clients: map[*client]struct{}{}}
		h.rooms[code] = r
	}
	return r
}

func (r *room) broadcastLocked() {
	msg := stateMsg{Type: "state", Password: r.password, Check: check(r.password)}
	for c := range r.clients {
		if err := c.conn.WriteJSON(msg); err != nil {
			log.Printf("room write: %v", err)
		}
	}
}

func (h *hub) serveWS(w http.ResponseWriter, req *http.Request) {
	code := req.PathValue("code")
	if !roomCode.MatchString(code) {
		http.Error(w, "room code must be 1-32 chars of a-z, 0-9 or -", http.StatusBadRequest)
		return
	}
	conn, err := upgrader.Upgrade(w, req, nil)
	if err != nil {
		return // Upgrade has already written the HTTP error
	}
	defer conn.Close()

	r := h.room(code)
	c := &client{conn: conn}

	r.mu.Lock()
	r.clients[c] = struct{}{}
	msg := stateMsg{Type: "state", Password: r.password, Check: check(r.password)}
	err = conn.WriteJSON(msg)
	r.mu.Unlock()
	if err != nil {
		r.remove(c)
		return
	}
	defer r.remove(c)

	conn.SetReadLimit(4096)
	for {
		var in setMsg
		if err := conn.ReadJSON(&in); err != nil {
			return
		}
		if in.Type != "set" {
			continue
		}
		r.mu.Lock()
		r.password = in.Password
		r.broadcastLocked()
		r.mu.Unlock()
	}
}

func (r *room) remove(c *client) {
	r.mu.Lock()
	delete(r.clients, c)
	r.mu.Unlock()
}
