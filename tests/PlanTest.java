package app.avto.poll;

import java.time.*;
import java.util.*;

public final class PlanTest {
    static long at(int day,String time) {
        return Plan.morning(LocalDate.of(2026,12,day),Plan.minute(time));
    }
    static void check(boolean ok){if(!ok)throw new AssertionError();}
    public static void main(String[] args) {
        Plan p=new Plan(540,600,10,0,10);
        long now=at(14,"08:40");
        for(int i=0;i<7;i++){
            now=p.next(now,false);
            check(now==at(14,"09:00")+i*600000L && p.open(now));
        }
        check(p.next(now,false)==at(15,"09:00"));
        check(!p.open(at(14,"10:01"))&&!p.open(at(13,"09:00")));
        check(p.next(at(18,"09:30"),true)==at(21,"09:00"));
        check(p.next(at(14,"09:16"),false)==at(14,"09:20"));
        Plan q=new Plan(495,542,13,2,7);
        check(q.next(at(14,"08:54"),false)==at(14,"09:02"));
        Random r=new Random(42);
        for(int i=0;i<10000;i++){
            long d=q.target(now,r)-now;
            check(d>=120000 && d<420000);
        }
        Plan instant=new Plan(540,600,1,0,0);
        check(instant.target(now,r)==now && instant.deadline(now)>now);
        try {new Plan(540,600,0,2,3);throw new AssertionError();}catch(IllegalArgumentException ok){}
        try {new Plan(540,600,10,7,2);throw new AssertionError();}catch(IllegalArgumentException ok){}
        System.out.println("OK: 7 checks, weekends, late start, uneven interval, delay ranges, invalid input");
    }
}
