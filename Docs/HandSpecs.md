# Hand interaction specs (how a real person does it)

Row numbers match Docs/InteractionInventory.md. L = left hand, R = right hand.
Grip types: GRIP (full wrap, thumb opposed), PINCH (thumb + index/middle), FLAT (palm on surface), CRADLE (palm up, fingers loose).

## F. Foundation (do once, before any row)
- F1 Body height: if the target is under 0.9 m, squat (0.6-0.9 m); under 0.45 m, kneel on one knee. Lower hips + camera together over ~0.35 s, rise after release. Never stretch arms > 95% length. Above 1.6 m: rise slightly on toes / lift chin.
- F2 Authored grips: each interactable may have child empties GripL / GripR (position + rotation = palm pose) and optional "Pose" tag (GRIP/PINCH/FLAT/CRADLE). Use them first; fall back to computed only if missing. Add a Gizmo (small hand-axis lines) so grips are visible in Scene view.
- F3 Surface snap: for FLAT/PINCH contacts, raycast from the hand toward the target; place the palm/fingertips 5-10 mm off the real mesh surface, palm normal = -surface normal. No floating, no sinking.
- F4 Finger contact: curl each finger until a short spherecast from its tip touches the object, then stop (clamped to the pose's max). Little finger curls a bit more, index a bit less; thumb opposes. Fingers ease 2-3x faster than arms.
- F5 Approach: reach starts 0.15 s after E, hand arrives with a soft ease-out, small overshoot < 1 cm; off-hand relaxes to side, never crosses the face. Keep elbows below/outside the camera.
- F6 Release: fingers open first (0.1 s), then arm returns (0.25 s).

## Rows
1. Field crate (lid 0.77): squat. L+R GRIP on the lid's front edge, shoulder width, fingers hooked under the lip, thumbs on top. Pry: lean back 5-8 deg in 3 small tugs, lid lifts 5-10 cm on the last. Then R reaches inside (PINCH) and lifts the papers out to chest.
2. Survey post (1.47/1.18): stand. L FLAT holds the papers against the post at 1.3 m; R PINCH works the twine/knot at 1.47 with small wrist twists; then both PINCH the paper's top corners and bring it to chest height.
3. Pump log box (log at 0.31): kneel. L GRIP holds the box lid open at its edge; R PINCH draws the log out and lifts it to chest while rising.
4. Bridge door: stand, feet staggered. L+R FLAT on the real door mesh at chest-shoulder height, shoulder width, fingers up and slightly spread. Body leans 10-15 deg into the door, pushes in 2-3 shoves with short pauses; hands stay planted (F3).
5. Lever WORK LIGHTS (1.42): stand. R GRIP around the knob, thumb wrapped. L FLAT braced on the panel 20 cm to the side. Wrist follows the lever arc, forearm stays in line; body dips slightly as it pulls down.
6./7. Levers COMMS HUB / ANTENNA (1.18): as #5 with a slight knee bend (F1 squat light).
8. Tuning dial (0.15 above table): R three-finger PINCH on the knob rim (thumb, index, middle), the wrist rotates with the dial angle. L FLAT rests on the table beside the radio.
9. Handset: L GRIP the handle, lift to the left ear while talking (handset partly visible at the screen's left edge). R stays free for the grid picker. Put back: lay it down, fingers open.
10. Coax lead: L CRADLE holds the coil at waist; R PINCH holds the plug end in front of the chest, ready to plug.
11.-13. Sockets (0.36): kneel. L holds the coil; R PINCH pushes the plug into the jack with a 2-3 cm push and a small click jolt; wrong jack = push, stop, pull back.
14. Lantern: R GRIP on the bail; arm hanging relaxed forward-right at hip height so the lantern is in the lower-right view. Small pendulum swing with walking (max 8 deg), no body clipping. Raise to chest in dark areas (optional).
15. Signal beacon: squat. Aim at the kindling 0.4-0.6 m above the ground (add a "Kindling" child target). R lowers the lantern to it and tilts it slightly; L FLAT shields the flame from the wind.
16. Power diagram (wall, 1.40): stand. L+R PINCH the TOP corners, unpin, hold it at chest-chin height ~0.45 m from the eyes, slightly tilted toward the camera, covering under 40% of the screen; then the readable text panel opens and the hands hide behind it. Re-pin with R pressing the top centre.
17. Maintenance card (nail, 1.45): R PINCH the top edge near the nail, lift it off, L joins at the bottom corner; read as #16. Hang back: R hooks it on the nail.
18. Channel log (flat on table): bend slightly. R fingers FLAT slide the sheet 3-4 cm to the table edge, thumb goes under, PINCH and lift; L joins; read as #16. Put back: lay it flat, slide off fingers.
