//go:build !windows

package main

import (
	"os"
	"os/exec"
)

const updaterName = "Client"

func startUpdater(program string) error {
	command := exec.Command(program)
	command.Stdout, command.Stderr = os.Stdout, os.Stderr
	return command.Start()
}
