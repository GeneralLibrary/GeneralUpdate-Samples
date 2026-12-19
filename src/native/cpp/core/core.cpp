#include "core.h"

// build.ps1 sets it with -DCORE_VERSION=2.0.0.0.
#ifndef CORE_VERSION
#define CORE_VERSION 0.0.0.0
#endif

#define CPP_TEXT_INNER(value) #value
#define CPP_TEXT(value) CPP_TEXT_INNER(value)

extern "C" const char* core_version() { return CPP_TEXT(CORE_VERSION); }
