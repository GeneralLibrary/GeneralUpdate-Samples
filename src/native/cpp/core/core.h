// The dynamic library a C++ release ships next to its executable.
#pragma once

#if defined(_WIN32) && defined(CPP_CORE_EXPORTS)
#define CPP_CORE_API __declspec(dllexport)
#elif defined(_WIN32)
#define CPP_CORE_API __declspec(dllimport)
#else
#define CPP_CORE_API __attribute__((visibility("default")))
#endif

// The version of a release is compiled into both the executable and the library.
extern "C" CPP_CORE_API const char* core_version();
