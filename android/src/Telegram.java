package app.avto.poll;

import android.content.*;
import android.os.Build;
import android.security.keystore.*;
import android.util.Base64;
import org.drinkless.tdlib.Client;
import org.drinkless.tdlib.TdApi;
import java.io.File;
import java.security.*;
import java.util.Arrays;
import java.util.concurrent.*;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;
import static org.drinkless.tdlib.TdApi.*;

final class Telegram {
    static final ExecutorService io=Executors.newSingleThreadExecutor();
    static volatile Client client;
    static volatile AuthorizationState auth;
    static volatile String error="";
    static volatile Runnable changed;
    static boolean ready(){return auth instanceof AuthorizationStateReady;}
    static void update(){Runnable r=changed;if(r!=null)r.run();}
    static String protect(String value,boolean encrypt) throws Exception {
        KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);
        String alias="avto.session";
        if(!ks.containsAlias(alias) && encrypt) {
            KeyGenerator gen=KeyGenerator.getInstance("AES","AndroidKeyStore");
            gen.init(new KeyGenParameterSpec.Builder(alias,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
            gen.generateKey();
        }
        Key key=ks.getKey(alias,null);
        Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
        if(encrypt) {
            c.init(Cipher.ENCRYPT_MODE,key);
            return Base64.encodeToString(c.getIV(),2)+"."+Base64.encodeToString(c.doFinal(value.getBytes("UTF-8")),2);
        }
        String[] parts=value.split("\\.");
        c.init(Cipher.DECRYPT_MODE,key,new GCMParameterSpec(128,Base64.decode(parts[0],2)));
        return new String(c.doFinal(Base64.decode(parts[1],2)),"UTF-8");
    }
    static void configure(Context c,String id,String hash) throws Exception {
        if(!hash.matches("[A-Fa-f0-9]{32}") || Integer.parseInt(id)<=0)throw new IllegalArgumentException("Проверьте API ID и API hash");
        byte[] db=new byte[32];new SecureRandom().nextBytes(db);
        Alarm.prefs(c).edit().putInt("api",Integer.parseInt(id)).putString("hash",protect(hash,true))
            .putString("db",protect(Base64.encodeToString(db,2),true)).commit();
        connect(c);
    }
    static synchronized void connect(Context context) throws Exception {
        if(client!=null)return;
        Context c=context.getApplicationContext();
        SharedPreferences p=Alarm.prefs(c);
        if(!p.contains("api"))return;
        String hash=protect(p.getString("hash",""),false);
        byte[] key=Base64.decode(protect(p.getString("db",""),false),2);
        String dir=new File(c.getNoBackupFilesDir(),"td").getAbsolutePath();
        Client.execute(new SetLogVerbosityLevel(0));
        client=Client.create(result->{
            if(!(result instanceof UpdateAuthorizationState))return;
            auth=((UpdateAuthorizationState)result).authorizationState;
            error="";
            if(auth instanceof AuthorizationStateWaitTdlibParameters) {
                io.execute(()->send(new SetTdlibParameters(false,dir,dir,key,true,true,true,false,
                    p.getInt("api",0),hash,"ru",Build.MODEL,Build.VERSION.RELEASE,"1.0")));
            }
            if(auth instanceof AuthorizationStateClosed){
                client=null; Alarm.stop(c);
                p.edit().remove("groupId").remove("authorId").remove("api").remove("hash").commit();
            }
            update();
        },null,null);
    }
    static void send(TdApi.Function<?> f){
        client.send(f,r->{
            if(r instanceof TdApi.Error){
                TdApi.Error e=(TdApi.Error)r;
                error="Telegram · "+e.code+" · "+e.message.replaceAll("[^A-Z0-9_ ].*","");update();
            }
        });
    }
    static void login(String s){
        AuthorizationState a=auth;
        if(a instanceof AuthorizationStateWaitPhoneNumber)send(new SetAuthenticationPhoneNumber(s,null));
        else if(a instanceof AuthorizationStateWaitCode)send(new CheckAuthenticationCode(s));
        else if(a instanceof AuthorizationStateWaitEmailAddress)send(new SetAuthenticationEmailAddress(s));
        else if(a instanceof AuthorizationStateWaitEmailCode)send(new CheckAuthenticationEmailCode(new EmailAddressAuthenticationCode(s)));
        else if(a instanceof AuthorizationStateWaitPassword)send(new CheckAuthenticationPassword(s));
    }
    @SuppressWarnings("unchecked")
    static <T extends TdApi.Object> T call(TdApi.Function<T> request) throws Exception {
        CompletableFuture<TdApi.Object> f=new CompletableFuture<>();
        client.send(request,f::complete);
        TdApi.Object r=f.get(22,TimeUnit.SECONDS);
        if(r instanceof TdApi.Error)throw new Exception("Telegram · ошибка "+((TdApi.Error)r).code);
        return (T)r;
    }
    static long findGroup(String title) throws Exception {
        long id=0;
        for(long candidate:call(new SearchChatsOnServer(title,null,30)).chatIds){
            Chat chat=call(new GetChat(candidate));
            if(!title.equals(chat.title) || !(chat.type instanceof ChatTypeBasicGroup || chat.type instanceof ChatTypeSupergroup)) continue;
            if(id!=0 && id!=candidate)throw new Exception("Есть несколько групп с этим названием");
            id=candidate;
        }
        if(id==0) throw new Exception("Группа не найдена. Проверьте точное название.");
        return id;
    }
    static long sender(Message m){
        if(m.senderId instanceof MessageSenderUser)return ((MessageSenderUser)m.senderId).userId;
        if(m.senderId instanceof MessageSenderChat)return ((MessageSenderChat)m.senderId).chatId;
        return 0;
    }
    static String senderName(long id) throws Exception {
        if(id<0)return call(new GetChat(id)).title;
        User u=call(new GetUser(id));
        return (u.firstName+" "+u.lastName).trim();
    }
    static Poll poll(Message msg){
        return msg.content instanceof MessagePoll?((MessagePoll)msg.content).poll:null;
    }
    static boolean matches(Message msg,long group,long author,long now) {
        Poll p=poll(msg);
        return p!=null && msg.chatId==group && sender(msg)==author && msg.forwardInfo==null &&
            Plan.day(msg.date*1000L).equals(Plan.day(now)) &&
            p.question.text.trim().equals("Приступил к практике "+Plan.DATE.format(Plan.at(now)));
    }
    static boolean safe(Poll p){
        return p!=null && !p.isClosed && p.voteRestrictionReason==null && p.type instanceof PollTypeRegular &&
            !p.allowsMultipleAnswers && p.options.length==1 && "Приступил".equals(p.options[0].text.text.trim()) &&
            !p.options[0].isChosen && !p.options[0].isBeingChosen;
    }
    static Message[] polls(long group) throws Exception {
        return call(new SearchChatMessages(group,null,"",null,0,0,50,new SearchMessagesFilterPoll())).messages;
    }
    static Message latest(long group) throws Exception {
        for(Message m:polls(group)) {
            Poll p=poll(m);
            if(p!=null && m.forwardInfo==null && p.question.text.trim().matches("Приступил к практике [0-9]{2}\\.[0-9]{2}") &&
                p.options.length==1 && "Приступил".equals(p.options[0].text.text.trim()) && sender(m)!=0)return m;
        }
        throw new Exception("Не найден образец опроса за последние 50 опросов");
    }
    static Message today(long group,long author,long now) throws Exception {
        Message result=null;
        for(Message m:polls(group)) if(matches(m,group,author,now)){
            if(result!=null)throw new Exception("Два опроса за сегодня. Ответ отменён.");
            result=m;
        }
        return result;
    }
}
