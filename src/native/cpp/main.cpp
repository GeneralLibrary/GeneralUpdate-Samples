// A published C++ program for the GeneralUpdate cross-language samples.
//
// Neither side links against the other. This program only starts update/Client.exe; the Client
// downloads the new release and starts update/Upgrade.exe, which replaces this .exe and the
// .dll beside it like any other files. Core never stops a running host itself, so the two
// cooperate through one file: the Upgrade creates generalupdate.stop beside the executable and
// waits until this program exits.
#include "core/core.h"

#include <chrono>
#include <cstdio>
#include <cstring>
#include <filesystem>
#include <string>
#include <thread>

#ifdef _WIN32
#include <windows.h>
#else
#include <sys/types.h>
#include <unistd.h>
#endif

// build.ps1 sets it with -DAPP_VERSION=2.0.0.0.
#ifndef APP_VERSION
#define APP_VERSION 0.0.0.0
#endif

#define CPP_TEXT_INNER(value) #value
#define CPP_TEXT(value) CPP_TEXT_INNER(value)

namespace {

constexpr char kName[] = "cpp-app";
constexpr char kStopFile[] = "generalupdate.stop";
constexpr char kVersion[] = CPP_TEXT(APP_VERSION);
namespace fs = std::filesystem;

// Console output is optional: it is lost when the updater relaunches this program. Flushed
// every time, because a redirected C stream is buffered until the program ends.
void Say(const std::string& message) {
  std::printf("%s\n", message.c_str());
  std::fflush(stdout);
}

bool HasFlag(int argc, char** argv, const char* flag) {
  for (int i = 1; i < argc; ++i) {
    if (std::strcmp(argv[i], flag) == 0) return true;
  }
  return false;
}

fs::path ProgramDirectory() {
#ifdef _WIN32
  std::wstring buffer(32768, L'\0');
  const DWORD length = GetModuleFileNameW(nullptr, buffer.data(), static_cast<DWORD>(buffer.size()));
  return length == 0 ? fs::path() : fs::path(buffer.data()).parent_path();
#else
  std::error_code error;
  return fs::read_symlink("/proc/self/exe", error).parent_path();
#endif
}

long ProcessId() {
#ifdef _WIN32
  return static_cast<long>(GetCurrentProcessId());
#else
  return static_cast<long>(getpid());
#endif
}

// Starts the updater without waiting for it and keeps this program's standard output, so a
// caller that redirected it still sees what the updater reports.
bool StartUpdater(const fs::path& program) {
#ifdef _WIN32
  STARTUPINFOW startup{};
  startup.cb = sizeof(startup);
  startup.dwFlags = STARTF_USESTDHANDLES;
  startup.hStdInput = GetStdHandle(STD_INPUT_HANDLE);
  startup.hStdOutput = GetStdHandle(STD_OUTPUT_HANDLE);
  startup.hStdError = GetStdHandle(STD_ERROR_HANDLE);
  PROCESS_INFORMATION process{};
  // CREATE_NO_WINDOW: a program without a console must not flash one for its updater.
  const BOOL started = CreateProcessW(program.c_str(), nullptr, nullptr, nullptr, TRUE,
                                      CREATE_NO_WINDOW, nullptr, nullptr, &startup, &process);
  if (!started) return false;
  CloseHandle(process.hThread);
  CloseHandle(process.hProcess);
  return true;
#else
  std::fflush(stdout);
  const pid_t child = fork();
  if (child == 0) {
    execl(program.c_str(), program.c_str(), static_cast<char*>(nullptr));
    _exit(127);
  }
  return child > 0;
#endif
}

}  // namespace

int main(int argc, char** argv) {
  const bool ignore_stop = HasFlag(argc, argv, "--ignore-stop");
  if (HasFlag(argc, argv, "--version")) {
    Say(std::string(kName) + " " + kVersion);
    return 0;
  }
  const fs::path directory = ProgramDirectory();
  const fs::path stop_file = directory / kStopFile;

  char banner[160];
  std::snprintf(banner, sizeof banner, "%s %s pid=%ld language=c++ core=%s", kName, kVersion,
                ProcessId(), core_version());
  Say(banner);
  if (HasFlag(argc, argv, "--check-update")) {
    // The whole integration: start the updater that ships beside the program.
#ifdef _WIN32
    const fs::path client = directory / "update" / "Client.exe";
#else
    const fs::path client = directory / "update" / "Client";
#endif
    if (!StartUpdater(client)) Say(std::string(kName) + ": cannot start the updater");
  }

  // Keep running until the upgrade process asks this program to exit.
  std::error_code error;
  while (ignore_stop || !fs::exists(stop_file, error)) {
    std::this_thread::sleep_for(std::chrono::milliseconds(100));
    error.clear();
  }
  fs::remove(stop_file, error);
  Say(std::string(kName) + ": " + kStopFile +
      " found, exiting so the upgrade can replace the files");
  return 0;
}
