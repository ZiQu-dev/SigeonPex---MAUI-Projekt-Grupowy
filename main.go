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

func newMux(h *hub) *http.ServeMux {
	mux := http.NewServeMux()
	mux.HandleFunc("GET /rooms/{code}/ws", h.serveWS)
	mux.HandleFunc("POST /check", checkHandler)
	mux.HandleFunc("GET /status", h.statusJSON)
	mux.HandleFunc("GET /{$}", h.index)
	return mux
}

func writeJSON(w http.ResponseWriter, v any) {
	w.Header().Set("Content-Type", "application/json")
	_ = json.NewEncoder(w).Encode(v)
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
	writeJSON(w, check(in.Password))
}

func main() {
	h := newHub()
	go h.run(time.Second)

	port := os.Getenv("PORT")
	if port == "" {
		port = "8080"
	}
	addr := ":" + port
	log.Printf("API gry w hasło słucha na %s", addr)
	log.Fatal(http.ListenAndServe(addr, newMux(h)))
}
