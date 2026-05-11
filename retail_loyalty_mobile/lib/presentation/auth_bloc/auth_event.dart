import 'package:equatable/equatable.dart';

abstract class AuthEvent extends Equatable {
  const AuthEvent();

  @override
  List<Object?> get props => [];
}

class AuthStarted extends AuthEvent {
  const AuthStarted();
}

class AuthPhoneSubmitted extends AuthEvent {
  final String phone;

  const AuthPhoneSubmitted(this.phone);

  @override
  List<Object?> get props => [phone];
}

class AuthCodeSubmitted extends AuthEvent {
  final String code;

  const AuthCodeSubmitted(this.code);

  @override
  List<Object?> get props => [code];
}

class AuthBackToPhoneRequested extends AuthEvent {
  const AuthBackToPhoneRequested();
}

class AuthLogoutRequested extends AuthEvent {
  const AuthLogoutRequested();
}
