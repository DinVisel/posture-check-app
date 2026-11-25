# Phase 3 — Full app

**Goal:** turn the measurements into a clear, non-diagnostic result for the parent, a reward for the child, pictures of the child's positions for the parent, and reminders, with voice and sound.

**Storyboard frames:** 7, 8.
**Starts after:** Phase 2 gives stable values 3 times in a row.

**Not in the app:** saving results, child profiles, a PDF report and a specialist list. Nothing is stored on the phone; a result and its pictures exist only in memory until the check is closed or started again.

## Scope

| Part | Frame | Notes |
| --- | --- | --- |
| Result logic | 7 | Flags from the five measurements |
| Badge for finishing | 7 | The child sees only the badge, never the flags |
| Parent result screen | 8 | "This is not a diagnosis." on every result |
| Position pictures | 8 | Still pictures of the front, side and pose positions with the posture lines drawn on, shown on the parent screen; kept in memory only |
| Reminder for the next check | 8 | Local notification the parent sets from the result screen (Unity Mobile Notifications package); the phone holds it, the app saves nothing; generic text, no result in it |
| Voice lines and sound effects | All | Audio files named by line id, played with `AudioSource` |

## Scripts

| Script | Phase 3 work |
| --- | --- |
| `ResultLogic.cs` | Measurements → flags → result text |
| `PositionSnapshot.cs` | Still pictures of the positions with their body points (memory only) |
| `Reminder.cs` | Next-check notification: permission on tap, scheduled N months ahead, replaces an earlier one |
| `AudioPlayer.cs` | Voice lines and sounds, keyed by line id |
| `FlowController.cs` | Add states: `Badge`, `ParentResult` |

## Result rules (plan section 6)

- 0 flags: "Looks good. Next check in 3 months."
- 1+ flags: "We noticed a few signs. You may think of seeing a doctor." Then the flagged signs in plain words.
- Every result screen says "This is not a diagnosis."
- Final wording and thresholds reviewed before the test (open question: can a physiotherapist check them? Ask the lecturer).

## Steps

1. **3.1 Result logic** — `ResultLogic.cs` with Unity Test Framework tests on the flag rules.
2. **3.2 Badge + parent result screen** — child/parent split.
3. **3.3 Storage + child profiles** — dropped: the app saves nothing and has no profiles.
4. **3.4 Position pictures** — snapshots of each position on the parent result screen (replaces the PDF report and specialist list, which were dropped).
5. **3.5 Reminders** — local notification for the next check, scheduled from the result screen.
6. **3.6 Voice and sound** — `AudioPlayer.cs`, wire to mascot lines.
7. **3.7 Store release (optional)** — App Store / Google Play listing if needed.

## Done when — usability test (5 adult testers, ~10 min each)

| What we measure | Target |
| --- | --- |
| Testers who finish with no help | 4 of 5 |
| Testers who say the next step is "see a doctor" when signs are found | 5 of 5 |
| Testers who think the app gave a diagnosis | 0 of 5 |

Plus: repeating one person's check 3 times gives the same flags.

## Needs from the design team

- Badge: PNG (or 3D model)
- Result screen with the position pictures: Figma frames
- Voice lines and sounds: MP3/WAV named by line id
- Result and referral wording: sheet, reviewed by the lecturer

## Risks

| Risk | Fallback |
| --- | --- |
| Result sounds like a diagnosis | "Not a diagnosis" on every result; wording reviewed before the test |
| Filming children | Test with adults; no video saved or sent |

## Deliverables

Result and parent screens with position pictures, reminders, voice; usability test notes.
