package main

import (
	"encoding/json"
	"html/template"
	"net/http"
)

type statusView struct {
	Rules       int `json:"rules"`
	Rooms       int `json:"rooms"`
	SecondsLeft int `json:"seconds_left"`
	GuessWords  int `json:"guess_words"`
}

var indexTmpl = template.Must(template.New("index").Parse(`<!doctype html>
<html lang="pl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>API gry w hasło</title>
<style>
body { font-family: -apple-system, system-ui, sans-serif; margin: 2rem; }
td { padding: .4rem 1.2rem .4rem 0; }
</style>
</head>
<body>
<h1>API gry w hasło</h1>
<table>
<tr><td>Reguły</td><td>{{.Rules}}</td></tr>
<tr><td>Pokoje</td><td>{{.Rooms}}</td></tr>
<tr><td>Sekund do nowego słowa Wordle</td><td>{{.SecondsLeft}}</td></tr>
<tr><td>Słowa do zgadywania</td><td>{{.GuessWords}}</td></tr>
</table>
<p><a href="/status">Ten sam wynik jako JSON</a></p>
</body>
</html>
`))

func (h *hub) status() statusView {
	h.mu.Lock()
	rooms := len(h.rooms)
	h.mu.Unlock()
	return statusView{
		Rules:       len(rules),
		Rooms:       rooms,
		SecondsLeft: secondsLeft(now()),
		GuessWords:  len(guessList),
	}
}

func (h *hub) statusJSON(w http.ResponseWriter, _ *http.Request) {
	w.Header().Set("Content-Type", "application/json")
	_ = json.NewEncoder(w).Encode(h.status())
}

func (h *hub) index(w http.ResponseWriter, _ *http.Request) {
	w.Header().Set("Content-Type", "text/html; charset=utf-8")
	_ = indexTmpl.Execute(w, h.status())
}
