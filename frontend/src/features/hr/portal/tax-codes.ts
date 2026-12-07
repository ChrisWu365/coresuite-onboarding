/** The IR330 tax codes. Mirrors `TaxCodes.cs` in the Hr module (`backend/src/Modules/CoreSuite.Modules.Hr/Candidates/TaxCodes.cs`). */
export const taxCodes = [
  'M', 'ME', 'M SL', 'ME SL', 'SB', 'S', 'SH', 'ST', 'SA', 'SB SL', 'S SL', 'SH SL', 'ST SL', 'SA SL', 'CAE', 'EDW', 'NSW', 'STC', 'WT',
] as const

/** The employee KiwiSaver contribution rates in percent. Mirrors `KiwiSaver.Rates` (3.5 % is the default since 1 April 2026). */
export const kiwiSaverRates = ['3', '3.5', '4', '6', '8', '10'] as const
