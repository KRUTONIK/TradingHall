import 'package:equatable/equatable.dart';
import 'package:retail_loyalty_mobile/domain/models/token_session.dart';

enum AuthStep { checkingSession, phone, register, code, authenticated }

class AuthState extends Equatable {
  final AuthStep step;
  final TokenSession? session;
  final String? phone;
  final bool isLoading;
  final String? error;

  const AuthState({
    required this.step,
    this.session,
    this.phone,
    this.isLoading = false,
    this.error,
  });

  const AuthState.checking()
      : step = AuthStep.checkingSession,
        session = null,
        phone = null,
        isLoading = false,
        error = null;

  AuthState copyWith({
    AuthStep? step,
    TokenSession? session,
    String? phone,
    bool? isLoading,
    String? error,
    bool clearError = false,
    bool clearSession = false,
  }) =>
      AuthState(
        step: step ?? this.step,
        session: clearSession ? null : session ?? this.session,
        phone: phone ?? this.phone,
        isLoading: isLoading ?? this.isLoading,
        error: clearError ? null : error ?? this.error,
      );

  @override
  List<Object?> get props => [step, session, phone, isLoading, error];
}
