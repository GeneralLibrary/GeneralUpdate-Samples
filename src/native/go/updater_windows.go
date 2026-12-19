//go:build windows

package main

import (
	"os"
	"os/exec"
	"syscall"
)

const updaterName = "Client.exe"

func startUpdater(program string) error {
	command := exec.Command(program)
	command.Stdout, command.Stderr = os.Stdout, os.Stderr
	// CREATE_NO_WINDOW: a program without a console must not flash one for its updater.
	command.SysProcAttr = &syscall.SysProcAttr{CreationFlags: 0x08000000}
	return command.Start()
}
