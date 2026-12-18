import sys, pretty_midi
pm = pretty_midi.PrettyMIDI(sys.argv[1])
notes = [n for i in pm.instruments if not i.is_drum for n in i.notes]
notes.sort(key=lambda n: (n.start, n.pitch))
print(len(pm.instruments), [ (i.name, i.program, len(i.notes)) for i in pm.instruments], file=sys.stderr)
t0 = min(n.start for n in notes)
print(len(notes), 'notes', round(max(n.end for n in notes)-t0,1), 's', 'pitch', min(n.pitch for n in notes), max(n.pitch for n in notes), file=sys.stderr)
print(';'.join('%.2f:%.2f:%d:%.2f' % (n.start-t0, max(0.1, n.end-n.start), n.pitch, min(1.0, 0.3 + n.velocity/127*0.8)) for n in notes))
