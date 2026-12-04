package main

import (
	"math/rand"
	"time"
)

var now = time.Now

const rotation = 5 * time.Minute

var wordleWords = []string{
	"crane", "slate", "trace", "crate", "roast", "pilot", "ghost", "plant",
	"bread", "mouse", "light", "stone", "river", "magic", "tiger", "pizza",
	"lemon", "candy", "eagle", "frost", "grape", "honey", "ivory", "jelly",
	"kayak", "lunar", "maple", "noble", "olive", "piano", "quilt", "raven",
	"solar", "tulip", "ultra", "vivid", "whale", "xenon", "yacht", "zebra",
	"brick", "chair", "dance", "eaten", "flame", "giant", "hyper", "jolly",
	"knife", "latte", "mango", "nerdy", "ocean", "pearl", "quark", "robin",
	"sugar", "tango", "unity", "vodka", "waltz", "young", "zesty", "bingo",
}

func wordleBucket() int64 {
	return now().Unix() / int64(rotation/time.Second)
}

func currentWordle() string {
	r := rand.New(rand.NewSource(wordleBucket()))
	return wordleWords[r.Intn(len(wordleWords))]
}

func secondsLeft() int {
	return int(int64(rotation/time.Second) - now().Unix()%int64(rotation/time.Second))
}
