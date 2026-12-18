// A published Go program for the GeneralUpdate cross-language samples.
//
// Neither side links against the other. This program only starts update/Client; the Client
// downloads the new release and starts update/Upgrade, which replaces this binary like any
// other file. Core never stops a running host itself, so the two cooperate through one file:
// the Upgrade creates generalupdate.stop beside the executable and waits until this program
// exits.
package main

import (
	"fmt"
	"os"
	"path/filepath"
	"time"
)

const (
	name     = "go-app"
	stopFile = "generalupdate.stop"
)

// build.ps1 sets it with -ldflags "-X main.version=2.0.0.0".
var version = "0.0.0.0"

func main() {
	if has(os.Args[1:], "--version") {
		fmt.Println(name, version)
		return
	}
	exe, err := os.Executable()
	if err != nil {
		return
	}
	dir := filepath.Dir(exe)
	stop := filepath.Join(dir, stopFile)

	fmt.Printf("%s %s pid=%d language=go\n", name, version, os.Getpid())
	if has(os.Args[1:], "--check-update") {
		// The whole integration: start the updater that ships beside the program.
		if err := startUpdater(filepath.Join(dir, "update", updaterName)); err != nil {
			fmt.Printf("%s: cannot start the updater: %v\n", name, err)
		}
	}

	// Keep running until the upgrade process asks this program to exit.
	for has(os.Args[1:], "--ignore-stop") || !exists(stop) {
		time.Sleep(100 * time.Millisecond)
	}
	os.Remove(stop)
	fmt.Printf("%s: %s found, exiting so the upgrade can replace the files\n", name, stopFile)
}

func has(args []string, flag string) bool {
	for _, arg := range args {
		if arg == flag {
			return true
		}
	}
	return false
}

func exists(path string) bool {
	_, err := os.Stat(path)
	return err == nil
}
