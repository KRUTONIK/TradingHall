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

class AuthRegistrationSubmitted extends AuthEvent {
  final String phone;
  final String name;

  const AuthRegistrationSubmitted({required this.phone, required this.name});

  @override
  List<Object?> get props => [phone, name];
}

class AuthCodeSubmitted extends AuthEvent {
  final String code;

  const AuthCodeSubmitted(this.code);

  @override
  List<Object?> get props => [code];
}

class AuthRegisterModeRequested extends AuthEvent {
  const AuthRegisterModeRequested();
}

class AuthLoginModeRequested extends AuthEvent {
  const AuthLoginModeRequested();
}

class AuthBackToPhoneRequested extends AuthEvent {
  const AuthBackToPhoneRequested();
}

class AuthLogoutRequested extends AuthEvent {
  const AuthLogoutRequested();
}
