import 'package:equatable/equatable.dart';
import 'package:retail_loyalty_mobile/domain/models/offer.dart';

class OffersState extends Equatable {
  final List<Offer> offers;
  final bool isLoading;
  final String? error;

  const OffersState({this.offers = const [], this.isLoading = false, this.error});

  OffersState copyWith({
    List<Offer>? offers,
    bool? isLoading,
    String? error,
    bool clearError = false,
  }) =>
      OffersState(
        offers: offers ?? this.offers,
        isLoading: isLoading ?? this.isLoading,
        error: clearError ? null : error ?? this.error,
      );

  @override
  List<Object?> get props => [offers, isLoading, error];
}
