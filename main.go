package main

import (
	"encoding/json"
	"log"
	"net/http"
	"os"
	"time"
)

type ruleResult struct {
	Text   string `json:"text"`
	Passed bool   `json:"passed"`
}

type checkResponse struct {
	Valid bool         `json:"valid"`
	Rules []ruleResult `json:"rules"`
}

func check(p string) checkResponse {
	res := checkResponse{Valid: true}
	for _, r := range rules {
		ok := r.Check(p)
		res.Rules = append(res.Rules, ruleResult{Text: r.Text, Passed: ok})
		if !ok {
			res.Valid = false
			break
		}
	}
	return res
}

func newServer() (*http.ServeMux, *hub) {
	mux := http.NewServeMux()
	h := newHub()
	mux.HandleFunc("GET /rooms/{code}/ws", h.serveWS)
	mux.HandleFunc("POST /check", checkHandler)
	mux.HandleFunc("GET /status", h.statusJSON)
	mux.HandleFunc("GET /{$}", h.index)
	return mux, h
}

func newMux() *http.ServeMux {
	mux, _ := newServer()
	return mux
}

func checkHandler(w http.ResponseWriter, r *http.Request) {
	r.Body = http.MaxBytesReader(w, r.Body, 4096)
	var in struct {
		Password string `json:"password"`
	}
	if err := json.NewDecoder(r.Body).Decode(&in); err != nil {
		http.Error(w, `oczekiwano JSON-a: {"password": "..."}`, http.StatusBadRequest)
		return
	}
	w.Header().Set("Content-Type", "application/json")
	_ = json.NewEncoder(w).Encode(check(in.Password))
}

func main() {
	mux, h := newServer()
	go h.run(time.Second)

	addr := ":8080"
	if port := os.Getenv("PORT"); port != "" {
		addr = ":" + port
	}
	log.Printf("API gry w hasło słucha na %s", addr)
	log.Fatal(http.ListenAndServe(addr, mux))
}
