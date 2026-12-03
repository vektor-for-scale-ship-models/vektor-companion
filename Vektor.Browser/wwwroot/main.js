import { dotnet } from './_framework/dotnet.js';
// The managed entry point imports the Web Serial module before creating Avalonia.
await dotnet.run();
