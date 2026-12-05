; Build twice with 64tass -D calypso=0 or -D calypso=1.
.cpu "65c02"
.enc "ascii"
.cdef 0,127,0
setnam = $ffbd
setlfs = $ffba
open = $ffc0
close = $ffc3
chkin = $ffc6
chkout = $ffc9
clrchn = $ffcc
chrin = $ffcf
chrout = $ffd2
readst = $ffb7
rdtim = $ffde

* = $0801
.word basic_end, 10
.byte $9e
.text "2061", 0
basic_end: .word 0
entry:
    cld
    lda $00
    sta original_bank
    lda #config_end-config
    ldx #<config
    ldy #>config
    jsr open_input
    bcs bad_config
    jsr chrin
    cmp #'@'
    bne bad_config
    ldx #0
read_endpoint:
    phx
    jsr chrin
    plx
    cmp #13
    beq endpoint_done
    cmp #10
    beq endpoint_done
    sta endpoint,x
    inx
    cpx #21
    bcc read_endpoint
    bra bad_config
endpoint_done:
    stz endpoint,x
    jsr close_file
    ldx #0
    ldy #0
parse_octet:
    phy
    jsr decimal
    ply
    bcs bad_config
    lda value+1
    bne bad_config
    lda value
    sta ipv4,y
    iny
    lda endpoint,x
    inx
    cpy #4
    beq parse_port
    cmp #'.'
    beq parse_octet
    bra bad_config
parse_port:
    cmp #':'
    bne bad_config
    jsr decimal
    bcs bad_config
    lda endpoint,x
    bne bad_config
    lda value
    ora value+1
    bne load_driver
bad_config:
    jsr close_file
    lda #<config_error
    ldx #>config_error
    jmp report
load_driver:
    lda #driver_end-driver
    ldx #<driver
    ldy #>driver
    jsr open_input
    bcs bad_driver
.if calypso
    lda #2
    sta $00
.endif
load_byte:
    jsr chrin
    pha
    jsr readst
    and #$bf
    bne bad_driver_pop
    pla
driver_store:
    sta driver_address
    inc driver_store+1
    bne load_status
    inc driver_store+2
    lda driver_store+2
    cmp #>(driver_address+$2000)
    beq bad_driver
load_status:
    jsr readst
    beq load_byte
    jsr close_file
    lda driver_address
    cmp #$4c
    bne bad_driver
    jsr exchange
    bcs failed
    lda count
    cmp #40
    bne failed
    lda checksum
    cmp #<52824
    bne failed
    lda checksum+1
    cmp #>52824
    bne failed
    lda #<success
    ldx #>success
    bra report
bad_driver_pop:
    pla
bad_driver:
    jsr close_file
    lda #<driver_error
    ldx #>driver_error
    bra report
failed:
    lda #<failure
    ldx #>failure
report:
    ldy original_bank
    sty $00
    sta message+1
    stx message+2
    jsr print_message
    lda #log_end-log_file
    ldx #<log_file
    ldy #>log_file
    jsr setnam
    lda #2
    ldx #8
    ldy #2
    jsr setlfs
    jsr open
    bcs report_done
    ldx #2
    jsr chkout
    bcs report_done
    jsr print_message
report_done:
    jmp close_file
print_message:
    ldx #0
print_byte:
message:
    lda $ffff,x
    beq print_done
    phx
    jsr chrout
    plx
    inx
    bra print_byte
print_done:
    rts
open_input:
    jsr setnam
    lda #2
    ldx #8
    ldy #2
    jsr setlfs
    jsr open
    bcs open_done
    ldx #2
    jsr chkin
open_done:
    rts
close_file:
    jsr clrchn
    lda #2
    jmp close

decimal:
    stz value
    stz value+1
    stz digits
decimal_digit:
    lda endpoint,x
    sec
    sbc #'0'
    cmp #10
    bcs decimal_done
    sta digit
    inc digits
    lda digits
    cmp #6
    bcs decimal_error
    lda value
    sta twice
    lda value+1
    sta twice+1
    asl twice
    rol twice+1
    asl value
    rol value+1
    asl value
    rol value+1
    asl value
    rol value+1
    clc
    lda value
    adc twice
    sta value
    lda value+1
    adc twice+1
    sta value+1
    bcs decimal_error
    clc
    lda value
    adc digit
    sta value
    bcc decimal_next
    inc value+1
    beq decimal_error
decimal_next:
    inx
    bra decimal_digit
decimal_done:
    lda digits
    beq decimal_error
    clc
    rts
decimal_error:
    sec
    rts

exchange:
.if calypso
    ldx #23
-   stz $04,x
    dex
    bpl -
    ldx #3
-   lda ipv4,x
    sta $04,x
    dex
    bpl -
    lda #4
    sta $14
    lda #1
    sta $16
    lda value
    sta $17
    lda value+1
    sta $18
    jsr $a000
    lda $04
    bne exchange_error
    jsr start_timeout
wait_connected:
    jsr $a00c
    lda $04
    and #6
    cmp #2
    beq send_calypso
    jsr check_timeout
    bcc wait_connected
    bra calypso_error
send_calypso:
    stz $04
    lda #selector_end-selector
    sta $05
    stz $06
    lda #<selector
    sta $07
    lda #>selector
    sta $08
    jsr $a006
    lda $04
    bne calypso_error
    lda $05
    cmp #selector_end-selector
    bne calypso_error
    jsr start_timeout
calypso_poll:
    jsr $a00c
    lda $04
    lsr
    bcs calypso_read
    and #3
    cmp #1
    bne calypso_close
    jsr check_timeout
    bcc calypso_poll
    bra calypso_error
calypso_read:
    stz $04
    lda #1
    sta $05
    stz $06
    lda #<incoming
    sta $07
    lda #>incoming
    sta $08
    jsr $a009
    lda $04
    bne calypso_error
    lda $05
    beq calypso_poll
    lda incoming
    jsr add_byte
    bcc calypso_poll
calypso_error:
    sec
    bra calypso_finish
calypso_close:
    clc
calypso_finish:
    php
    stz $04
    jsr $a003
    plp
    rts
.else
    lda #4
    ldx #$e0
    ldy #$9f
    jsr $8000
    bcs exchange_error
    jsr $8018
    bcs exchange_error
    ldx #<endpoint
    ldy #>endpoint
    jsr $801b
    bcs exchange_error
    jsr start_timeout
serial_send:
    ldx sent
    lda selector,x
    jsr $8009
    bcc serial_sent
    cmp #1
    bne serial_error
    jsr check_timeout
    bcc serial_send
    bra serial_error
serial_sent:
    inc sent
    lda sent
    cmp #selector_end-selector
    bne serial_send
serial_read:
    jsr $8006
    bcc serial_received
    cmp #6
    beq serial_close
    cmp #1
    bne serial_error
    jsr check_timeout
    bcc serial_read
    bra serial_error
serial_received:
    jsr add_byte
    bcc serial_read
serial_error:
    sec
    bra serial_finish
serial_close:
    clc
serial_finish:
    php
    jsr $801e
    plp
    rts
.endif
exchange_error:
    sec
    rts

; RDTIM counts video frames. The low byte is sufficient for a three-second deadline.
start_timeout:
    jsr rdtim
    sta start_tick
    rts
check_timeout:
    jsr rdtim
    sec
    sbc start_tick
    cmp #180
    rts
add_byte:
    pha
    asl checksum
    rol checksum+1
    pla
    adc checksum
    sta checksum
    bcc +
    inc checksum+1
+   inc count
    lda count
    cmp #41
    rts

config: .text "FIXTURE.CFG,S,R"
config_end:
.if calypso
driver_address = $a000
driver: .text "NET.BIN,S,R"
success: .text "CALYPSO PASS 40 BYTES CHECKSUM 52824", 13, 0
.else
driver_address = $8000
driver: .text "x16net.bin,S,R"
success: .text "TEXELEC PASS 40 BYTES CHECKSUM 52824", 13, 0
.endif
driver_end = driver + (calypso ? 11 : 14)
log_file: .text "FIXTURE.LOG,S,W"
log_end:
config_error: .text "FAIL: EXPECTED FIXTURE.CFG WITH @IP:PORT", 13, 0
driver_error: .text "FAIL: COULD NOT LOAD NETWORK DRIVER", 13, 0
failure: .text "FAIL: CONNECTION OR FIXTURE RESPONSE", 13, 0
selector: .text "/x16net-fixture", 13, 10
selector_end:
endpoint: .fill 22, 0
ipv4: .fill 4, 0
value: .word 0
twice: .word 0
digits: .byte 0
digit: .byte 0
original_bank: .byte 0
start_tick: .byte 0
checksum: .word 0
count: .byte 0
incoming: .byte 0
sent: .byte 0
