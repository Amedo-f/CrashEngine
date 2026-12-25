// Amedo 2026-12-24
#ifdef FOAM_PIECES
#define WATER_PIECES
#define WATER_FOAM
#endif
#ifdef MODERN_FOAM
#define MODERN_WATER
#define WATER_FOAM
#endif
#ifdef WATER_PIECES
#define MODERN_WATER
#endif
