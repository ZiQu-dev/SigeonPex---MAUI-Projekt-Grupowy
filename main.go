package main

import (
	"encoding/json"
	"log"
	"net/http"
	"os"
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

func newMux() *http.ServeMux {
	mux := http.NewServeMux()
	h := &hub{rooms: map[string]*room{}}
	mux.HandleFunc("GET /rooms/{code}/ws", h.serveWS)
	mux.HandleFunc("GET /wordle", func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("Content-Type", "application/json")
		_ = json.NewEncoder(w).Encode(map[string]any{
			"answer":       currentWordle(),
			"seconds_left": secondsLeft(),
		})
	})
	mux.HandleFunc("POST /check", func(w http.ResponseWriter, r *http.Request) {
		r.Body = http.MaxBytesReader(w, r.Body, 4096)
		var in struct {
			Password string `json:"password"`
		}
		if err := json.NewDecoder(r.Body).Decode(&in); err != nil {
			http.Error(w, `expected JSON body: {"password": "..."}`, http.StatusBadRequest)
			return
		}
		w.Header().Set("Content-Type", "application/json")
		_ = json.NewEncoder(w).Encode(check(in.Password))
	})
	return mux
}

func main() {
	addr := ":8080"
	if port := os.Getenv("PORT"); port != "" {
		addr = ":" + port
	}
	log.Printf("password game API listening on %s", addr)
	log.Fatal(http.ListenAndServe(addr, newMux()))
}
