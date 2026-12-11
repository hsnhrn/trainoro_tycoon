using System.Runtime.CompilerServices;

// Lets the EditMode tests reach internal view helpers (e.g. RoomsView.Spans, the wall-opening cutter).
[assembly: InternalsVisibleTo("Trainoro.Tests.EditMode")]
