using System;
using System.Runtime.InteropServices;

// Compile with Practice.cs and /main:Practice.WindowSelectionTests.
partial class Practice {
    public static class WindowSelectionTests {
        static void Expect(bool ok) {
            if(!ok)throw new Exception("Window selection regression");
        }
        public static void Main(){
            Chat="Учебная группа";
            Expect(IsChat("\u200eУчебная группа – (123)"));
            Expect(!IsChat("Учебная группа 2 – (123)"));
            Expect(IsMainCandidate("Qt6120QWindowIcon",0));
            Expect(!IsMainCandidate("Qt6120QWindowToolSaveBits",0));
            Expect(!IsMainCandidate("Qt6120QWindowPopup",0));
            Expect(!IsMainCandidate("Other",0x80));
            Expect(!IsMainCandidate("Other",0x08000000));
            var extra=new IntPtr(1);
            var main=new IntPtr(2);
            var windows=new[]{extra,main};
            Expect(SelectWindow(windows,x=>false,x=>x==main)==main);
            Expect(SelectWindow(windows,x=>x==main,x=>{throw new Exception();})==main);
            Expect(SelectWindow(windows,x=>false,x=>false)==IntPtr.Zero);
            Expect(SelectWindow(new IntPtr[0],x=>true,x=>true)==IntPtr.Zero);
            foreach(bool exact in new[]{true,false}){
                bool refused=false;
                try {SelectWindow(windows,x=>exact,x=>true);}
                catch(Exception e){refused=e.Message.Contains("нескольких");}
                Expect(refused);
            }
            Console.WriteLine("OK: 13 chat selection checks");
            Author="Тестовый автор";
            var day=new DateTime(2026,12,14,9,0,0);
            var poll=new Poll {Sender=Author, Question=Topic+DateLabel(day), Status="Опрос, 21 голос", Options="Приступил (100%, 21)"};
            Expect(poll.Ready(day));
            Expect(!poll.Ready(day.AddDays(1)));
            poll.Options+=" ✓";
            Expect(poll.Voted && !poll.Ready(day));
            poll.Options=Answer;
            poll.Status="Опрос, Закрыто";
            Expect(!poll.Ready(day));
            poll.Status="Опрос";
            poll.Sender="Другой автор";
            Expect(!poll.Ready(day));
            Expect(!Allowed(day.AddMinutes(10),day,Deadline(day)));
            Expect(Allowed(day.AddMinutes(9),day,Deadline(day)));
            Console.WriteLine("OK: 7 poll and deadline checks");
            Expect(Marshal.SizeOf(typeof(MouseInput))==40);
            Expect(Marshal.OffsetOf(typeof(MouseInput),"mouse").ToInt32()==8);
            Expect(Marshal.OffsetOf(typeof(MouseData),"flags").ToInt32()==12);
            Expect(Marshal.OffsetOf(typeof(MouseData),"extra").ToInt32()==24);
            var events=ClickPair();
            Expect(events.Length==2 && events[0].mouse.flags==2 && events[1].mouse.flags==4);
            Console.WriteLine("OK: 5 Windows x64 INPUT checks");
        }
    }
}
