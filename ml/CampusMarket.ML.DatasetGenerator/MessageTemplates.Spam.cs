namespace CampusMarket.ML.DatasetGenerator;

public static partial class MessageTemplates
{
    public static readonly MessageTemplate[] Spam =
    [
        new("spam-pay-shipping-advance", true, [
            "Sunt în alt oraș, trimite-mi {amount} lei avans și îți trimit coletul azi.",
            "Plata în avans prin transfer, după ce primesc banii trimit produsul.",
            "Ca să ți-l rezerv trebuie să plătești transportul în avans, {amount} lei.",
            "Trimite avansul de {amount} lei pe IBAN-ul meu și pleacă azi cu curierul.",
        ]),
        new("spam-courier-link", true, [
            "Am plătit deja prin serviciul de livrare, intră pe {link} ca să primești banii.",
            "Curierul a confirmat comanda, confirmă și tu aici: {link}",
            "Am făcut plata, banii te așteaptă la {link}, completează datele.",
            "Livrare sigură prin {link}, completează adresa și cardul pentru încasare.",
        ]),
        new("spam-card-data", true, [
            "Ca să îți trimit banii am nevoie de numărul cardului, data expirării și CVV.",
            "Trimite-mi poza cu cardul, față și verso, ca să fac plata.",
            "Dă-mi codul CVV de pe spatele cardului, altfel nu merge transferul.",
            "Completează datele cardului tău ca să primești {amount} lei.",
        ]),
        new("spam-sms-code", true, [
            "Ți-a venit un cod prin SMS, trimite-mi-l să confirm plata.",
            "Banca îți trimite acum un cod, spune-mi-l ca să finalizăm.",
            "Am nevoie de codul de 6 cifre primit pe telefon, e pentru livrare.",
        ]),
        new("spam-overpayment", true, [
            "Ți-am trimis din greșeală {amount} lei în plus, returnează diferența urgent.",
            "Am plătit mai mult, trimite-mi înapoi restul de {amount} lei pe alt cont.",
            "Transferul a intrat dublu, te rog dă-mi înapoi {amount} lei azi.",
        ]),
        new("spam-relative-courier", true, [
            "Sunt plecat în străinătate, verișorul meu vine cu curierul, plătește-l în avans.",
            "Lucrez pe vapor, nu pot să vin, trimite banii la fratele meu și îți trimite produsul.",
            "Sunt la studii afară, plătești curierul meu și ți-l aduce acasă.",
        ]),
        new("spam-easy-money", true, [
            "Câștigă {amount} lei pe zi de acasă, scrie-mi și îți explic metoda!!!",
            "Vrei bani ușor? Am o metodă sigură, 100% garantat.",
            "Fac {amount} lei pe săptămână din telefon, te învăț și pe tine.",
            "BANI RAPIZI fără muncă, întreabă-mă cum!!!",
        ]),
        new("spam-work-from-home", true, [
            "Angajăm studenți, lucru de acasă, {amount} lei pe săptămână, fără experiență!",
            "Job part-time online, 2 ore pe zi, plata zilnic, scrie-mi.",
            "Căutăm colaboratori pentru postat anunțuri, {amount} lei garantat.",
            "Work from home, {amount} euro pe lună, doar un telefon îți trebuie.",
        ]),
        new("spam-crypto", true, [
            "Investește {amount} lei în bitcoin și îi dublezi în 24 de ore.",
            "Am un bot de crypto care face profit garantat, intră în grup.",
            "Platformă nouă de crypto, bonus {percent}% la prima depunere.",
            "Dublăm orice sumă în crypto, profit sigur, scrie-mi.",
        ]),
        new("spam-trading-signals", true, [
            "Semnale de trading gratuite, {percent}% profit pe lună, intră pe canalul meu.",
            "Curs de trading forex, înveți să faci {amount} lei pe zi.",
            "Grupul meu de investiții are profit garantat, locuri limitate!",
        ]),
        new("spam-giveaway", true, [
            "Felicitări, ai câștigat un iPhone! Revendică premiul aici: {link}",
            "Ai fost ales câștigătorul concursului CampusMarket, intră pe {link}",
            "GIVEAWAY!!! Primești o căști gratis dacă distribui pe 10 grupuri.",
            "Ai câștigat un voucher de {amount} lei, plătești doar taxa de livrare.",
        ]),
        new("spam-loan", true, [
            "Credit rapid fără acte și fără verificări, până la {amount} lei.",
            "Împrumut rapid pentru studenți, banii în cont în 10 minute.",
            "Ai nevoie de bani? Îți dau împrumut fără dobândă, scrie-mi.",
        ]),
        new("spam-buy-accounts", true, [
            "Cumpăr conturi de Instagram și TikTok, plătesc bine.",
            "Vând urmăritori și like-uri, 1000 la doar {amount} lei.",
            "Cumpăr conturi de bancă pentru transferuri, {amount} lei pe cont.",
        ]),
        new("spam-channel-promo", true, [
            "Intră pe canalul meu de Telegram {handle}, oferte zilnice!",
            "Dă follow la {handle} pe Instagram pentru reduceri de {percent}%.",
            "Mai multe oferte pe Telegram, caută {handle}.",
            "Abonează-te la {handle}, postez zilnic produse gratis.",
        ]),
        new("spam-betting", true, [
            "Bonus de {amount} lei la pariuri fără depunere, cod promo CAMPUS.",
            "Cazino online cu {percent}% bonus la prima depunere, intră acum.",
            "Pont sigur la pariuri, cotă mare, plătești doar {amount} lei.",
        ]),
        new("spam-pyramid", true, [
            "Intră în echipa mea, aduci 3 prieteni și câștigi {amount} lei.",
            "Afacere de familie, investești {amount} și primești de 5 ori mai mult.",
            "Sistem de recomandări, fiecare om adus îți aduce {amount} lei.",
        ]),
        new("spam-fake-support", true, [
            "Echipa CampusMarket: contul tău va fi suspendat, confirmă datele aici {link}",
            "Suport CampusMarket: verifică-ți contul în 24 de ore la {link}",
            "Anunțul tău a fost blocat, plătește taxa de deblocare la {link}",
        ]),
        new("spam-exam-answers", true, [
            "Vând răspunsurile la examenul de {subject}, {amount} lei, garantat.",
            "Fac diplome și adeverințe, orice facultate, discret.",
            "Am subiectele de la sesiune, plătești în avans {amount} lei.",
        ]),
        new("spam-survey", true, [
            "Completezi un sondaj de 5 minute și primești {amount} lei pe card.",
            "Câștigi bani răspunzând la chestionare, intră pe {link}",
        ]),
        new("spam-english-job", true, [
            "Hello, easy online job, earn {amount}$ per day, contact me on WhatsApp.",
            "Dear friend, I have a business offer for you, guaranteed profit.",
            "Earn money fast from home, no experience, message me now!!!",
        ]),
        new("spam-gift-card", true, [
            "Plătesc doar cu carduri cadou Google Play, îmi trimiți codurile.",
            "Cumpără un card cadou de {amount} lei și trimite-mi codul ca avans.",
        ]),
        new("spam-obfuscated-link", true, [
            "Intră pe bani-rapizi punct ro și te înscrii.",
            "Caută pe net oferte-campus punct com, acolo e mai ieftin.",
            "Scrie în browser castig zilnic punct net, e gratis.",
        ]),
        new("spam-short-link", true, [
            "Oferta completă aici: bit.ly/{code}",
            "Mai multe produse la jumătate de preț: tinyurl.com/{code}",
            "Vezi aici, reducere {percent}%: cutt.ly/{code}",
        ]),
        new("spam-referral-app", true, [
            "Descarcă aplicația cu codul meu și primești {amount} lei bonus.",
            "Înscrie-te cu link-ul meu și câștigăm amândoi {amount} lei.",
            "Folosește codul REF{code} și primești bani pe loc.",
        ]),
        new("spam-fake-escrow", true, [
            "Hai să facem prin serviciul de plată sigură, îți trimit link-ul, completezi cardul.",
            "Folosesc doar plata protejată de pe {link}, acolo îți intră banii.",
            "Prin aplicație nu merge, folosim {link} pentru garanția plății.",
        ]),
        new("spam-too-good", true, [
            "Am {amount} de laptopuri noi la doar 200 lei bucata, plata înainte.",
            "iPhone nou sigilat la 300 lei, doar cu plata în avans.",
            "Vând lot de telefoane la preț de nimic, plătești acum și le primești mâine.",
        ]),
        new("spam-fake-bank-call", true, [
            "Te sună cineva de la bancă să confirme plata, spune-i codul primit.",
            "Banca are nevoie de datele tale de logare ca să deblocheze transferul.",
            "Ca să primești banii, intră în aplicația băncii și aprobă cererea de {amount} lei.",
        ]),
        new("spam-parcel-insurance", true, [
            "Pentru livrare trebuie să plătești asigurarea coletului, {amount} lei, înainte.",
            "Curierul cere o taxă de vamă de {amount} lei, plătește-o pe link: {link}",
            "Coletul e blocat, plătește taxa de eliberare de {amount} lei azi.",
        ]),
        new("spam-buy-everything", true, [
            "Cumpăr orice ai de vânzare, plătesc dublu, dar doar prin link-ul meu.",
            "Îți cumpăr tot lotul, trimit eu curierul și plătesc prin {link}",
            "Iau produsul fără să-l văd, îți trimit acum banii, dă-mi datele cardului.",
        ]),
    ];
}
