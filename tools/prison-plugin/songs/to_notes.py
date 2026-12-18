# Turns a piano recording into the note line /pianotest plays: "start:length:midi:velocity;..." (seconds).
# usage (Python 3.11 with basic-pitch[onnx]): python to_notes.py song.mp3 > song.notes
import sys, contextlib
from basic_pitch.inference import predict
from basic_pitch import ICASSP_2022_MODEL_PATH
with contextlib.redirect_stdout(sys.stderr):
    _, _, notes = predict(sys.argv[1], ICASSP_2022_MODEL_PATH, minimum_note_length=80, onset_threshold=0.4, frame_threshold=0.25)
notes = sorted(notes, key=lambda n: (n[0], n[2]))
print(';'.join('%.2f:%.2f:%d:%.2f' % (s, e - s, p, min(1.0, 0.55 + a * 0.6)) for s, e, p, a, *_ in notes))
